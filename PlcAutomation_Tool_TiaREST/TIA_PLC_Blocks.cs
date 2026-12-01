using Newtonsoft.Json;
using Siemens.Engineering;
using Siemens.Engineering.HW;
using Siemens.Engineering.HW.Features;
using Siemens.Engineering.Library.Types;
using Siemens.Engineering.SW;
using Siemens.Engineering.SW.Blocks;
using Siemens.Engineering.SW.Blocks.Interface;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security;
using System.Text;
using Tophinke.PlcAutomation.Tool.Consts;
using Tophinke.PlcAutomation.Tool.TiaREST.PLC.Helper;
using Tophinke.PlcAutomation.Tool.Types.PLC.Block;
using Tophinke.PlcAutomation.Tool.Types.PLC.FileBatch;
using static Tophinke.PlcAutomation.Tool.TiaREST.PLC.Helper.cTiaRequestHelpers;

namespace Tophinke.PlcAutomation.Tool.TiaREST.PLC {
  /// <summary>
  /// Stellt Methoden für den Zugriff auf PLC-Bausteine bereit.
  /// </summary>
  static internal class cTiaBlocks {
    /// <summary>
    /// Gibt die Liste aller PLC-Bausteine in einem TIA-Projekt zurück.
    /// </summary>
    /// <param name="context">HTTP-Anfrage-Kontext</param>
    /// <query name="processId">Prozess-ID des TIA-Projekts</query>
    /// <query name="projectName">Name des TIA-Projekts</query>
    /// <query name="filterTypes">Optionaler kommagetrennter Filter für die Bausteintypen (z. B. "FC,GlobalDB")</query>
    /// <query name="filterLanguages">Optionaler kommagetrennter Filter für die Programmiersprachen (z. B. "SCL,LAD")</query>
    /// <query name="path">Ordnerpfad in der TIA-Bausteinstruktur (nicht Dateisystem): ein Parameter je Ordnername vom Wurzelordner (path=A&amp;path=B); inkl. Unterordner</query>
    /// <returns>JSON-String mit der Liste der PLC-Bausteine je PLC oder Fehlermeldung</returns>
    [RestRoute(BlockRoutes.List)]
    static public string GetAll(HttpListenerContext context) {
      string processIdStr = context.Request.QueryString["processId"];
      string projectName = context.Request.QueryString["projectName"];
      string[] filterTypes = ReadListFilter(context, "filterTypes");
      string[] filterLanguages = ReadListFilter(context, "filterLanguages");
      string[] filterPath = ReadPathFilter(context);

      if (filterLanguages != null) {
        string[] knownLanguages = Enum.GetNames(typeof(ProgrammingLanguage));
        var unknown = filterLanguages.Where(l => !knownLanguages.Contains(l, StringComparer.OrdinalIgnoreCase)).ToList();
        if (unknown.Count > 0) {
          return ErrorResponse(context, HttpStatusCode.BadRequest, $"Error: Unknown programming language(s): {string.Join(", ", unknown)}. Allowed: {string.Join(", ", knownLanguages)}.");
        }
      }

      try {
        var retValue = TiaConnectionManager.Instance.ExecuteWithProject(context, processIdStr, projectName, project => {
          var list = new List<PlcList>();
          foreach (Device device in project.Devices) {
            foreach (DeviceItem deviceItem in device.DeviceItems) {
              SoftwareContainer container = deviceItem.GetService<SoftwareContainer>();
              if (container != null && container.Software is PlcSoftware plcSoftware) {
                PlcBlockGroup group = ResolveGroup<PlcBlockGroup>(plcSoftware.BlockGroup, filterPath, g => g.Groups, g => g.Name, out string[] groupPath);
                if (group == null) {
                  continue;
                }
                list.Add(new PlcList {
                  DeviceName = device.Name,
                  DeviceItemName = deviceItem.Name,
                  PlcName = plcSoftware.Name,
                  Blocks = GetAll(group, filterTypes, filterLanguages, groupPath)
                });
              }
            }
          }
          return list;
        });

        if (filterPath != null && retValue.Count == 0) {
          return ErrorResponse(context, HttpStatusCode.NotFound, $"Error: Block folder '{string.Join("/", filterPath)}' not found in any PLC.");
        }
        context.Response.ContentType = "application/json";
        return JsonConvert.SerializeObject(retValue, new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore });
      } catch (Siemens.Engineering.EngineeringObjectDisposedException ex) {
        Console.Error.WriteLine($"TIA session disposed: {ex.Message}");
        context.Response.StatusCode = (int)HttpStatusCode.ServiceUnavailable;
        context.Response.ContentType = "text/plain";
        return "Error: TIA session unavailable. Please re-open TIA Portal.";
      } catch (Exception ex) {
        Console.Error.WriteLine($"Error accessing TIA project: {ex.Message}");
        context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
        context.Response.ContentType = "text/plain";
        return $"Error accessing TIA project: {ex.Message}";
      }
    }

    /// <summary>
    /// Gibt den PLC-Baustein mit dem angegebenen Namen in einem TIA-Projekt zurück.
    /// </summary>
    /// <param name="context">HTTP-Anfrage-Kontext</param>
    /// <query name="processId">Prozess-ID des TIA-Projekts</query>
    /// <query name="projectName">Name des TIA-Projekts</query>
    /// <query name="blockName">Name des PLC-Bausteins</query>
    /// <query name="deviceName">Name der PLC-Station (DeviceName aus /api/plc/devices/list)</query>
    /// <query name="deviceItemName">Name der CPU/des Geräteelements (DeviceItemName aus /api/plc/devices/list)</query>
    /// <query name="format">Optional: "SD" oder "XML"; ohne Angabe SD für LAD/FBD/SCL/DB mit XML als Rückfall, sonst XML</query>
    /// <returns>JSON-String mit dem PLC-Baustein als SD-Dokument oder Fehlermeldung</returns>
    [RestRoute(BlockRoutes.Get)]
    static public string Get(HttpListenerContext context) {
      string processIdStr = context.Request.QueryString["processId"];
      string projectName = context.Request.QueryString["projectName"];
      string blockName = context.Request.QueryString["blockName"];
      string deviceName = context.Request.QueryString["deviceName"];
      string deviceItemName = context.Request.QueryString["deviceItemName"];
      string requestedFormat = context.Request.QueryString["format"];
      if (!string.IsNullOrWhiteSpace(requestedFormat)) {
        requestedFormat = ResolveImportFormat(requestedFormat, "");
        if (requestedFormat == null) {
          return ErrorResponse(context, HttpStatusCode.BadRequest, $"Error: Unknown format '{context.Request.QueryString["format"]}'. Allowed: SD, XML.");
        }
      }

      try {
        var retValue = TiaConnectionManager.Instance.ExecuteWithProject(context, processIdStr, projectName, project => {
          var errorMessage = cTiaProject.GetPlcSystemBlockGroup(project, deviceName, deviceItemName, out PlcSoftware plcSoftware, out PlcBlockGroup plcBlockGroup);
          if (errorMessage != null) {
            Console.Error.WriteLine(errorMessage);
            context.Response.StatusCode = (int)HttpStatusCode.NotFound;
            context.Response.ContentType = "text/plain";
            return errorMessage;
          }

          PlcBlock block = cTiaFindHelpers.FindBlock(plcBlockGroup, blockName);
          if (block == null) {
            errorMessage = $"Error: Block with name {blockName} not found in PLC software {plcSoftware.Name}.";
            Console.Error.WriteLine(errorMessage);
            context.Response.StatusCode = (int)HttpStatusCode.NotFound;
            context.Response.ContentType = "text/plain";
            return errorMessage;
          }

          errorMessage = Export(block, blockName, out string fileContent, out string multiLingualText, out string format, requestedFormat);
          if (errorMessage != null) {
            Console.Error.WriteLine(errorMessage);
            context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
            context.Response.ContentType = "text/plain";
            return errorMessage;
          }

          var data = new Data {
            DeviceName = deviceName,
            DeviceItemName = deviceItemName,
            PlcName = plcSoftware.Name,
            BlockName = block.Name,
            BlockNumber = block.Number,
            BlockType = block.GetType().Name,
            ProgrammingLanguage = block.ProgrammingLanguage.ToString(),
            Path = GetBlockPath(block),
            Library = cTiaLibraryHelpers.GetLibraryInfo(block),
            ModifiedDate = cTiaExportHelpers.TryGetUtcAttribute(block, "ModifiedDate"),
            Facts = BuildFacts(block),
            Format = format,
            Content = fileContent,
            MultiLingualText = multiLingualText
          };

          context.Response.ContentType = "application/json";
          return JsonConvert.SerializeObject(data);
        });
        return retValue;
      } catch (Siemens.Engineering.EngineeringObjectDisposedException ex) {
        Console.Error.WriteLine($"TIA session disposed: {ex.Message}");
        context.Response.StatusCode = (int)HttpStatusCode.ServiceUnavailable;
        context.Response.ContentType = "text/plain";
        return "Error: TIA session unavailable. Please re-open TIA Portal.";
      } catch (Exception ex) {
        Console.Error.WriteLine($"Error accessing TIA project: {ex.Message}");
        context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
        context.Response.ContentType = "text/plain";
        return $"Error accessing TIA project: {ex.Message}";
      }
    }

    /// <summary>
    /// Legt einen PLC-Baustein neu an oder überschreibt einen bestehenden Baustein (HTTP PUT).
    /// </summary>
    /// <param name="context">HTTP-Anfrage-Kontext</param>
    /// <query name="processId">Prozess-ID des TIA-Projekts</query>
    /// <query name="projectName">Name des TIA-Projekts</query>
    /// <query name="blockName">Name des PLC-Bausteins</query>
    /// <query name="deviceName">Name der PLC-Station (DeviceName aus /api/plc/devices/list)</query>
    /// <query name="deviceItemName">Name der CPU/des Geräteelements (DeviceItemName aus /api/plc/devices/list)</query>
    /// <body>PutRequest mit Content (SD oder XML), optional Format, MultiLingualText und Path</body>
    /// <returns>JSON-String mit PutResult oder Fehlermeldung</returns>
    [RestRoute(BlockRoutes.Put, "PUT")]
    static public string Put(HttpListenerContext context) {
      string processIdStr = context.Request.QueryString["processId"];
      string projectName = context.Request.QueryString["projectName"];
      string blockName = context.Request.QueryString["blockName"];
      string deviceName = context.Request.QueryString["deviceName"];
      string deviceItemName = context.Request.QueryString["deviceItemName"];

      if (string.IsNullOrWhiteSpace(blockName)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: blockName must be provided.");
      }

      PutRequest request;
      try {
        request = ReadBody<PutRequest>(context);
      } catch (Exception ex) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, $"Error: Invalid request body: {ex.Message}");
      }
      if (request == null || string.IsNullOrWhiteSpace(request.Content)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: Request body must contain Content.");
      }

      string format = ResolveImportFormat(request.Format, request.Content);
      if (format == null) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, $"Error: Unknown format '{request.Format}'. Allowed: {FormatSd}, {FormatXml}.");
      }
      string contentError = ValidateImportContent(format, request.Content, request.MultiLingualText);
      if (contentError != null) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, contentError);
      }
      string libraryError = cTiaLibraryHelpers.ResolveWriteOptions(request.LibraryMode, request.LibraryVersion, request.LibraryAuthor, request.LibraryComment, out LibraryWriteOptions library);
      if (libraryError != null) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, libraryError);
      }

      var source = new ImportSource {
        Format = format,
        Content = request.Content,
        MultiLingualText = request.MultiLingualText
      };
      return ImportBlock(context, processIdStr, projectName, deviceName, deviceItemName, blockName, request.Path, request.BlockNumber, library,
        (project, plc, targetPath) => ItemResult<ImportSource>.Ok(source));
    }

    /// <summary>
    /// Exportiert einen PLC-Baustein in Dateien in das angegebene Dateisystem-Verzeichnis (HTTP POST).
    /// Vorhandene Dateien des Bausteins (.s7dcl, .s7res, .xml) werden ersetzt.
    /// Alle Parameter liegen im JSON-Body; die URL enthält nur den Routenpfad.
    /// </summary>
    /// <param name="context">HTTP-Anfrage-Kontext</param>
    /// <body name="ProcessId" type="number">Prozess-ID des TIA-Projekts</body>
    /// <body name="ProjectName">Name des TIA-Projekts</body>
    /// <body name="DeviceName">Name der PLC-Station (DeviceName aus /api/plc/devices/list)</body>
    /// <body name="DeviceItemName">Name der CPU/des Geräteelements (DeviceItemName aus /api/plc/devices/list)</body>
    /// <body name="Directory">Absolutes Dateisystem-Verzeichnis; Dateien werden direkt dort geschrieben</body>
    /// <body name="BlockName">Name des PLC-Bausteins</body>
    /// <body name="Path" type="string[]">Optional: TIA-Ordner (Array); ohne Angabe wird der ganze PLC durchsucht</body>
    /// <returns>JSON-String mit FileData (inkl. Pfaden der exportierten Dateien) oder Fehlermeldung</returns>
    [RestRoute(BlockRoutes.GetFile, "POST")]
    static public string GetFile(HttpListenerContext context) {
      GetFileRequest request;
      try {
        request = ReadBody<GetFileRequest>(context);
      } catch (Exception ex) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, $"Error: Invalid request body: {ex.Message}");
      }
      string targetError = cTiaFileBatchHelpers.ValidatePlcTarget(request, out string processIdStr, out string projectName, out string deviceName, out string deviceItemName);
      if (targetError != null) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, targetError);
      }
      if (string.IsNullOrWhiteSpace(request.BlockName)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: BlockName must be provided.");
      }
      if (request.Path != null && request.Path.Any(string.IsNullOrWhiteSpace)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: Path must not contain empty folder names.");
      }
      string dirError = cTiaExportHelpers.ResolveDirectory(request.Directory, out string directory);
      if (dirError != null) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, dirError);
      }

      string blockName = request.BlockName.Trim();
      string[] tiaPath = request.Path;
      return cTiaFileBatchHelpers.ExecuteItem(context, processIdStr, projectName, project => {
        var errorMessage = cTiaProject.GetPlcSystemBlockGroup(project, deviceName, deviceItemName, out PlcSoftware plcSoftware, out PlcBlockGroup plcBlockGroup);
        if (errorMessage != null) {
          return ItemResult<FileData>.Fail(HttpStatusCode.NotFound, errorMessage);
        }
        return ExportBlockFiles(plcSoftware, plcBlockGroup, deviceName, deviceItemName, blockName, directory, tiaPath);
      });
    }

    /// <summary>
    /// Exportiert alle PLC-Bausteine eines TIA-Bausteinordners in ein Dateisystem-Verzeichnis (HTTP POST).
    /// Unterordner im TIA-Pfad relativ zu path werden als Unterverzeichnisse unter directory angelegt.
    /// Know-how-geschützte Bausteine werden übersprungen.
    /// Alle Parameter liegen im JSON-Body; die URL enthält nur den Routenpfad.
    /// </summary>
    /// <param name="context">HTTP-Anfrage-Kontext</param>
    /// <body name="ProcessId" type="number">Prozess-ID des TIA-Projekts</body>
    /// <body name="ProjectName">Name des TIA-Projekts</body>
    /// <body name="DeviceName">Name der PLC-Station (DeviceName aus /api/plc/devices/list)</body>
    /// <body name="DeviceItemName">Name der CPU/des Geräteelements (DeviceItemName aus /api/plc/devices/list)</body>
    /// <body name="Directory">Absolutes Dateisystem-Verzeichnis, das dem TIA-Ordner Path entspricht</body>
    /// <body name="Path" type="string[]">Optional: TIA-Startordner (Array); ohne Angabe die Baustein-Wurzel</body>
    /// <body name="Recursive" type="boolean">Unterordner einbeziehen (Standard: true)</body>
    /// <returns>JSON-String mit FileBatchResult von FileData oder Fehlermeldung</returns>
    [RestRoute(BlockRoutes.GetDir, "POST")]
    static public string GetDir(HttpListenerContext context) {
      string requestError = cTiaFileBatchHelpers.ReadGetDirRequest(context, out GetDirRequest request, out string processIdStr, out string projectName, out string deviceName, out string deviceItemName, out string directory, out bool recursive);
      if (requestError != null) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, requestError);
      }
      string[] folderPath = request.Path;

      return cTiaFileBatchHelpers.ExecuteBatch(context, processIdStr, projectName, project => {
        var errorMessage = cTiaProject.GetPlcSystemBlockGroup(project, deviceName, deviceItemName, out PlcSoftware plcSoftware, out PlcBlockGroup plcBlockGroup);
        if (errorMessage != null) {
          return ItemResult<FileBatchResult<FileData>>.Fail(HttpStatusCode.NotFound, errorMessage);
        }
        PlcBlockGroup group = ResolveGroup<PlcBlockGroup>(plcBlockGroup, folderPath, g => g.Groups, g => g.Name, out string[] groupPath);
        if (group == null) {
          return ItemResult<FileBatchResult<FileData>>.Fail(HttpStatusCode.NotFound, $"Error: Block folder '{string.Join("/", folderPath)}' not found in PLC software {plcSoftware.Name}.");
        }

        var batch = cTiaFileBatchHelpers.NewBatch<FileData>(deviceName, deviceItemName, plcSoftware);
        batch.Directory = directory;
        foreach (PlcBlock block in EnumerateBlocks(group, recursive)) {
          if (block.IsKnowHowProtected) {
            batch.Skipped.Add(new FileBatchSkipped { Name = block.Name, Reason = "know-how-protected" });
            continue;
          }
          string[] relative = cTiaExportHelpers.SkipPrefix(GetBlockPath(block), groupPath);
          errorMessage = cTiaExportHelpers.CombineDirectory(directory, relative, out string blockDir);
          if (errorMessage != null) {
            batch.Errors.Add(new FileBatchError { Name = block.Name, Path = GetBlockPath(block), StatusCode = (int)HttpStatusCode.BadRequest, Error = errorMessage });
            continue;
          }
          cTiaFileBatchHelpers.Collect(batch, ExportBlockFiles(plcSoftware, block, deviceName, deviceItemName, blockDir), block.Name, GetBlockPath(block));
        }
        return ItemResult<FileBatchResult<FileData>>.Ok(batch);
      });
    }

    /// <summary>
    /// Exportiert mehrere PLC-Bausteine in Dateien (wie GetFile für jeden Eintrag) (HTTP POST).
    /// Alle Parameter liegen im JSON-Body; die URL enthält nur den Routenpfad.
    /// </summary>
    /// <param name="context">HTTP-Anfrage-Kontext</param>
    /// <body name="ProcessId" type="number">Prozess-ID des TIA-Projekts</body>
    /// <body name="ProjectName">Name des TIA-Projekts</body>
    /// <body name="DeviceName">Name der PLC-Station (DeviceName aus /api/plc/devices/list)</body>
    /// <body name="DeviceItemName">Name der CPU/des Geräteelements (DeviceItemName aus /api/plc/devices/list)</body>
    /// <body name="Items" type="json">Array von Objekten: Directory, BlockName, optional Path</body>
    /// <returns>JSON-String mit FileBatchResult von FileData oder Fehlermeldung</returns>
    [RestRoute(BlockRoutes.GetFileList, "POST")]
    static public string GetFileList(HttpListenerContext context) {
      GetFileListRequest<PutFileListItem> request;
      try {
        request = ReadBody<GetFileListRequest<PutFileListItem>>(context);
      } catch (Exception ex) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, $"Error: Invalid request body: {ex.Message}");
      }
      string targetError = cTiaFileBatchHelpers.ValidatePlcTarget(request, out string processIdStr, out string projectName, out string deviceName, out string deviceItemName);
      if (targetError != null) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, targetError);
      }
      if (request.Items == null || request.Items.Count == 0) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: Request body must contain at least one entry in Items.");
      }
      if (request.Items.Any(i => i == null || string.IsNullOrWhiteSpace(i.BlockName) || string.IsNullOrWhiteSpace(i.Directory))) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: Every entry in Items needs Directory and BlockName.");
      }

      return cTiaFileBatchHelpers.ExecuteBatch(context, processIdStr, projectName, project => {
        var errorMessage = cTiaProject.GetPlcSystemBlockGroup(project, deviceName, deviceItemName, out PlcSoftware plcSoftware, out PlcBlockGroup plcBlockGroup);
        if (errorMessage != null) {
          return ItemResult<FileBatchResult<FileData>>.Fail(HttpStatusCode.NotFound, errorMessage);
        }
        var batch = cTiaFileBatchHelpers.NewBatch<FileData>(deviceName, deviceItemName, plcSoftware);
        foreach (PutFileListItem item in request.Items) {
          string dirError = cTiaExportHelpers.ResolveDirectory(item.Directory, out string directory);
          if (dirError != null) {
            batch.Errors.Add(new FileBatchError { Name = item.BlockName, Path = item.Path, StatusCode = (int)HttpStatusCode.BadRequest, Error = dirError });
            continue;
          }
          cTiaFileBatchHelpers.Collect(batch, ExportBlockFiles(plcSoftware, plcBlockGroup, deviceName, deviceItemName, item.BlockName.Trim(), directory, item.Path), item.BlockName, item.Path);
        }
        return ItemResult<FileBatchResult<FileData>>.Ok(batch);
      });
    }

    /// <summary>
    /// Legt einen PLC-Baustein aus Dateien neu an oder überschreibt einen bestehenden Baustein (HTTP PUT).
    /// Die Dateien werden aus Directory gelesen; Path ist der TIA-Zielordner (sonst der bisherige Ordner bzw. die Wurzel).
    /// </summary>
    /// <param name="context">HTTP-Anfrage-Kontext</param>
    /// <query name="processId">Prozess-ID des TIA-Projekts</query>
    /// <query name="projectName">Name des TIA-Projekts</query>
    /// <query name="blockName">Name des PLC-Bausteins</query>
    /// <query name="deviceName">Name der PLC-Station (DeviceName aus /api/plc/devices/list)</query>
    /// <query name="deviceItemName">Name der CPU/des Geräteelements (DeviceItemName aus /api/plc/devices/list)</query>
    /// <body name="Directory">Absolutes Dateisystem-Verzeichnis mit den Bausteindateien</body>
    /// <body name="Path" type="string[]">Optional: TIA-Zielordner (Array); sonst bisheriger Ordner bzw. Wurzel</body>
    /// <body name="Format">Optional: SimaticData/SD oder SimaticML/XML; leer = aus Dateien ableiten</body>
    /// <body name="BlockNumber" type="number">Optional: gewünschte Bausteinnummer</body>
    /// <body name="LibraryMode">Nur Bibliotheksinstanzen: InTest oder Release</body>
    /// <body name="LibraryVersion">Nur bei Release: Versionsnummer</body>
    /// <body name="LibraryAuthor">Nur bei Release: Autor</body>
    /// <body name="LibraryComment">Nur bei Release: Kommentar</body>
    /// <returns>JSON-String mit PutFileResult oder Fehlermeldung</returns>
    [RestRoute(BlockRoutes.PutFile, "PUT")]
    static public string PutFile(HttpListenerContext context) {
      string processIdStr = context.Request.QueryString["processId"];
      string projectName = context.Request.QueryString["projectName"];
      string blockName = context.Request.QueryString["blockName"];
      string deviceName = context.Request.QueryString["deviceName"];
      string deviceItemName = context.Request.QueryString["deviceItemName"];

      if (string.IsNullOrWhiteSpace(blockName)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: blockName must be provided.");
      }

      PutFileRequest request;
      try {
        request = ReadBody<PutFileRequest>(context);
      } catch (Exception ex) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, $"Error: Invalid request body: {ex.Message}");
      }
      if (request == null) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: Request body must contain Directory.");
      }

      string dirError = cTiaExportHelpers.ResolveDirectory(request.Directory, out string directory);
      if (dirError != null) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, dirError);
      }

      string requestedFormat = null;
      if (!string.IsNullOrWhiteSpace(request.Format)) {
        requestedFormat = ResolveImportFormat(request.Format, "");
        if (requestedFormat == null) {
          return ErrorResponse(context, HttpStatusCode.BadRequest, $"Error: Unknown format '{request.Format}'. Allowed: {FormatSd}, {FormatXml}.");
        }
      }
      string libraryError = cTiaLibraryHelpers.ResolveWriteOptions(request.LibraryMode, request.LibraryVersion, request.LibraryAuthor, request.LibraryComment, out LibraryWriteOptions library);
      if (libraryError != null) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, libraryError);
      }

      return ImportBlock(context, processIdStr, projectName, deviceName, deviceItemName, blockName, request.Path, request.BlockNumber, library,
        (project, plc, targetPath) => LoadImportFiles(directory, blockName, requestedFormat));
    }

    /// <summary>
    /// Importiert alle Bausteindateien aus einem Dateisystem-Verzeichnis (optional mit Unterverzeichnissen) (HTTP PUT).
    /// Directory entspricht dem TIA-Ordner Path; Unterverzeichnisse werden an Path angehängt.
    /// Jede Datei &lt;Name&gt;.s7dcl bzw. &lt;Name&gt;.xml mit Bausteininhalt wird wie bei PutFile importiert;
    /// Dateien von Datentypen und Tagtabellen werden übersprungen. Instanzen von Bibliothekstypen werden
    /// als In-Test-Version in ihren Typ geschrieben.
    /// </summary>
    /// <param name="context">HTTP-Anfrage-Kontext</param>
    /// <query name="processId">Prozess-ID des TIA-Projekts</query>
    /// <query name="projectName">Name des TIA-Projekts</query>
    /// <query name="deviceName">Name der PLC-Station (DeviceName aus /api/plc/devices/list)</query>
    /// <query name="deviceItemName">Name der CPU/des Geräteelements (DeviceItemName aus /api/plc/devices/list)</query>
    /// <body name="Directory">Absolutes Dateisystem-Verzeichnis, das dem TIA-Ordner Path entspricht</body>
    /// <body name="Path" type="string[]">Optional: TIA-Zielordner (Array); ohne Angabe die Baustein-Wurzel</body>
    /// <body name="Recursive" type="boolean">Unterverzeichnisse einbeziehen (Standard: true)</body>
    /// <body name="Format">Nur nötig, wenn .s7dcl und .xml denselben Namen haben</body>
    /// <returns>JSON-String mit FileBatchResult von PutFileResult oder Fehlermeldung</returns>
    [RestRoute(BlockRoutes.PutDir, "PUT")]
    static public string PutDir(HttpListenerContext context) {
      string processIdStr = context.Request.QueryString["processId"];
      string projectName = context.Request.QueryString["projectName"];
      string deviceName = context.Request.QueryString["deviceName"];
      string deviceItemName = context.Request.QueryString["deviceItemName"];

      string requestError = ReadPutDirRequest(context, out PutDirRequest request, out string directory, out string preferredFormat);
      if (requestError != null) {
        return requestError;
      }
      LibraryWriteOptions library = cTiaLibraryHelpers.InTestForInstances();

      return cTiaFileBatchHelpers.ExecuteBatch(context, processIdStr, projectName, project => {
        var errorMessage = cTiaProject.GetPlcSystemBlockGroup(project, deviceName, deviceItemName, out PlcSoftware plcSoftware, out PlcBlockGroup plcBlockGroup);
        if (errorMessage != null) {
          return ItemResult<FileBatchResult<PutResult>>.Fail(HttpStatusCode.NotFound, errorMessage);
        }
        var batch = cTiaFileBatchHelpers.NewBatch<PutResult>(deviceName, deviceItemName, plcSoftware);
        var scan = cTiaFileBatchHelpers.ScanDirectory(directory, request.Path, request.Recursive ?? true, cTiaFileBatchHelpers.KindBlock, preferredFormat, batch);
        if (scan.Failed) {
          return ItemResult<FileBatchResult<PutResult>>.Fail(scan.Status, scan.Error);
        }
        cTiaFileBatchHelpers.ImportAll(batch, scan.Value,
          entry => ImportBlock(project, plcSoftware, plcBlockGroup, deviceName, deviceItemName, entry.Name, entry.Path, null, library,
            (p, plc, targetPath) => LoadImportFiles(entry.Directory, entry.Name, entry.Format)),
          entry => entry.Name, entry => entry.Path);
        return ItemResult<FileBatchResult<PutResult>>.Ok(batch);
      });
    }

    /// <summary>
    /// Importiert mehrere PLC-Bausteine aus Dateien (wie PutFile für jeden Eintrag) (HTTP PUT).
    /// </summary>
    /// <param name="context">HTTP-Anfrage-Kontext</param>
    /// <query name="processId">Prozess-ID des TIA-Projekts</query>
    /// <query name="projectName">Name des TIA-Projekts</query>
    /// <query name="deviceName">Name der PLC-Station (DeviceName aus /api/plc/devices/list)</query>
    /// <query name="deviceItemName">Name der CPU/des Geräteelements (DeviceItemName aus /api/plc/devices/list)</query>
    /// <body name="Items" type="json">Array von Objekten: Directory, BlockName, optional Path/Format/BlockNumber</body>
    /// <body name="LibraryMode">Nur Bibliotheksinstanzen: InTest oder Release (gilt für alle Items)</body>
    /// <body name="LibraryVersion">Nur bei Release: Versionsnummer</body>
    /// <body name="LibraryAuthor">Nur bei Release: Autor</body>
    /// <body name="LibraryComment">Nur bei Release: Kommentar</body>
    /// <returns>JSON-String mit FileBatchResult von PutFileResult oder Fehlermeldung</returns>
    [RestRoute(BlockRoutes.PutFileList, "PUT")]
    static public string PutFileList(HttpListenerContext context) {
      string processIdStr = context.Request.QueryString["processId"];
      string projectName = context.Request.QueryString["projectName"];
      string deviceName = context.Request.QueryString["deviceName"];
      string deviceItemName = context.Request.QueryString["deviceItemName"];

      PutFileListRequest request;
      try {
        request = ReadBody<PutFileListRequest>(context);
      } catch (Exception ex) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, $"Error: Invalid request body: {ex.Message}");
      }
      if (request?.Items == null || request.Items.Count == 0) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: Request body must contain at least one entry in Items.");
      }
      if (request.Items.Any(i => i == null || string.IsNullOrWhiteSpace(i.BlockName) || string.IsNullOrWhiteSpace(i.Directory))) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: Every entry in Items needs Directory and BlockName.");
      }
      var formats = new Dictionary<PutFileListItem, string>();
      foreach (PutFileListItem item in request.Items) {
        if (string.IsNullOrWhiteSpace(item.Format)) {
          formats[item] = null;
        } else {
          formats[item] = ResolveImportFormat(item.Format, "");
          if (formats[item] == null) {
            return ErrorResponse(context, HttpStatusCode.BadRequest, $"Error: Unknown format '{item.Format}' for block {item.BlockName}. Allowed: {FormatSd}, {FormatXml}.");
          }
        }
      }
      string libraryError = cTiaLibraryHelpers.ResolveWriteOptions(request.LibraryMode, request.LibraryVersion, request.LibraryAuthor, request.LibraryComment, out LibraryWriteOptions library);
      if (libraryError != null) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, libraryError);
      }

      return cTiaFileBatchHelpers.ExecuteBatch(context, processIdStr, projectName, project => {
        var errorMessage = cTiaProject.GetPlcSystemBlockGroup(project, deviceName, deviceItemName, out PlcSoftware plcSoftware, out PlcBlockGroup plcBlockGroup);
        if (errorMessage != null) {
          return ItemResult<FileBatchResult<PutResult>>.Fail(HttpStatusCode.NotFound, errorMessage);
        }
        var batch = cTiaFileBatchHelpers.NewBatch<PutResult>(deviceName, deviceItemName, plcSoftware);
        cTiaFileBatchHelpers.ImportAll(batch, request.Items,
          item => {
            string dirError = cTiaExportHelpers.ResolveDirectory(item.Directory, out string directory);
            if (dirError != null) {
              return ItemResult<PutResult>.Fail(HttpStatusCode.BadRequest, dirError);
            }
            return ImportBlock(project, plcSoftware, plcBlockGroup, deviceName, deviceItemName, item.BlockName.Trim(), item.Path, item.BlockNumber, library,
              (p, plc, targetPath) => LoadImportFiles(directory, item.BlockName.Trim(), formats[item]));
          },
          item => item.BlockName, item => item.Path);
        return ItemResult<FileBatchResult<PutResult>>.Ok(batch);
      });
    }

    /// <summary>
    /// Liest und prüft den Body eines PutDir-Requests.
    /// </summary>
    /// <returns>Fehlermeldung (Antwort ist bereits gesetzt) oder null bei Erfolg</returns>
    static internal string ReadPutDirRequest(HttpListenerContext context, out PutDirRequest request, out string directory, out string preferredFormat) {
      directory = null;
      preferredFormat = null;
      try {
        request = ReadBody<PutDirRequest>(context);
      } catch (Exception ex) {
        request = null;
        return ErrorResponse(context, HttpStatusCode.BadRequest, $"Error: Invalid request body: {ex.Message}");
      }
      if (request == null) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: Request body must contain Directory.");
      }
      if (request.Path != null && request.Path.Any(string.IsNullOrWhiteSpace)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: Path must not contain empty folder names.");
      }
      string dirError = cTiaExportHelpers.ResolveDirectory(request.Directory, out directory);
      if (dirError != null) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, dirError);
      }
      if (!string.IsNullOrWhiteSpace(request.Format)) {
        preferredFormat = ResolveImportFormat(request.Format, "");
        if (preferredFormat == null) {
          return ErrorResponse(context, HttpStatusCode.BadRequest, $"Error: Unknown format '{request.Format}'. Allowed: {FormatSd}, {FormatXml}.");
        }
      }
      return null;
    }

    /// <summary>
    /// Legt einen PLC-Baustein neu an oder überschreibt einen bestehenden Baustein.
    /// Liegt ein bestehender Baustein in einem anderen Ordner als dem Ziel, wird er verschoben;
    /// die bisherige Bausteinnummer bleibt erhalten, sofern keine andere angegeben ist.
    /// Instanzen von Bibliothekstypen werden nur mit library.Mode InTest/Release geschrieben, und zwar
    /// als In-Test-Version des Typs (optional anschließend freigegeben).
    /// </summary>
    /// <param name="context">HTTP-Anfrage-Kontext</param>
    /// <param name="requestPath">Zielordner aus dem Request; null = bisheriger Ordner bzw. Wurzelordner</param>
    /// <param name="blockNumber">Gewünschte Bausteinnummer; null = bisherige Nummer bzw. automatisch</param>
    /// <param name="library">Optionen für Instanzen von Bibliothekstypen</param>
    /// <param name="loadSource">Liefert Format und Inhalt, sobald der Zielordner feststeht</param>
    /// <returns>JSON-String mit PutResult bzw. PutFileResult oder Fehlermeldung</returns>
    static private string ImportBlock(HttpListenerContext context, string processIdStr, string projectName, string deviceName, string deviceItemName,
      string blockName, string[] requestPath, int? blockNumber, LibraryWriteOptions library, ImportSourceLoader loadSource) {
      return cTiaFileBatchHelpers.ExecuteItem(context, processIdStr, projectName, project => {
        var errorMessage = cTiaProject.GetPlcSystemBlockGroup(project, deviceName, deviceItemName, out PlcSoftware plcSoftware, out PlcBlockGroup plcBlockGroup);
        if (errorMessage != null) {
          return ItemResult<PutResult>.Fail(HttpStatusCode.NotFound, errorMessage);
        }
        return ImportBlock(project, plcSoftware, plcBlockGroup, deviceName, deviceItemName, blockName, requestPath, blockNumber, library, loadSource);
      });
    }

    /// <summary>
    /// Legt einen PLC-Baustein in einer bereits ermittelten PLC-Software neu an oder überschreibt ihn (siehe oben).
    /// </summary>
    /// <returns>PutResult bzw. PutFileResult oder Fehler</returns>
    static private ItemResult<PutResult> ImportBlock(ProjectBase project, PlcSoftware plcSoftware, PlcBlockGroup plcBlockGroup, string deviceName, string deviceItemName,
      string blockName, string[] requestPath, int? blockNumber, LibraryWriteOptions library, ImportSourceLoader loadSource) {
      PlcBlock existing = cTiaFindHelpers.FindBlock(plcBlockGroup, blockName);
      string[] existingPath = existing != null ? GetBlockPath(existing) : null;
      string[] targetPath = requestPath ?? existingPath ?? new string[0];

      if (existing != null && existing.IsKnowHowProtected) {
        return ItemResult<PutResult>.Fail(HttpStatusCode.Conflict, $"Error: Block {blockName} is know-how-protected and cannot be overwritten.");
      }

      LibraryTypeInstanceInfo instanceInfo = cTiaLibraryHelpers.GetInstanceInfo(existing);
      string libraryMode = library.ModeFor(instanceInfo);
      if (instanceInfo != null) {
        string typeDescription = cTiaLibraryHelpers.Describe(instanceInfo.LibraryTypeVersion);
        if (libraryMode == cTiaLibraryHelpers.ModeNone) {
          return ItemResult<PutResult>.Fail(HttpStatusCode.Conflict,
            $"Error: Block {blockName} is an instance of {typeDescription} and cannot be overwritten by a plain import. " +
            $"Pass libraryMode '{cTiaLibraryHelpers.ModeInTest}' to write the content as in-test version of the type, " +
            $"or '{cTiaLibraryHelpers.ModeRelease}' to write and release it as a new version.");
        }
        if (!PathEquals(existingPath, targetPath)) {
          return ItemResult<PutResult>.Fail(HttpStatusCode.BadRequest,
            $"Error: Block {blockName} is an instance of {typeDescription} and cannot be moved to another folder by an import.");
        }
      } else if (libraryMode != cTiaLibraryHelpers.ModeNone) {
        return ItemResult<PutResult>.Fail(HttpStatusCode.BadRequest,
          $"Error: libraryMode is only allowed for existing instances of library types; block {blockName} " +
          (existing == null ? "does not exist." : "is not connected to a library type."));
      }

      ItemResult<ImportSource> loaded = loadSource(project, plcSoftware, targetPath);
      if (loaded.Failed) {
        return ItemResult<PutResult>.Fail(loaded.Status, loaded.Error);
      }
      ImportSource source = loaded.Value;

      // Der Import (v. a. aus SD-Dokumenten ohne Nummer) vergibt die Bausteinnummer neu;
      // die bisherige Nummer wird deshalb vorher gemerkt und danach wiederhergestellt.
      int? targetNumber = blockNumber ?? existing?.Number;
      bool? existingAutoNumber = existing?.AutoNumber;

      PlcBlock imported;
      string[] messages;
      string errorMessage;
      if (instanceInfo != null) {
        errorMessage = ImportTypeVersion(existing, instanceInfo, blockName, source, library, out messages);
        if (errorMessage != null) {
          return ItemResult<PutResult>.Fail(HttpStatusCode.InternalServerError, errorMessage + FormatMessages(messages));
        }
        imported = cTiaFindHelpers.FindBlock(plcBlockGroup, blockName);
      } else {
        PlcBlockGroup targetGroup = EnsureBlockGroup(plcBlockGroup, targetPath);

        // Liegt der Baustein in einem anderen Ordner als dem Ziel, wird er gesichert und gelöscht,
        // damit der Import ihn im Zielordner neu anlegt; bei einem Importfehler wird die Sicherung zurückgespielt.
        string backupXml = null;
        if (existing != null && !PathEquals(existingPath, targetPath)) {
          errorMessage = ExportAsXml(existing, "_backup_" + blockName, out backupXml);
          if (errorMessage != null) {
            return ItemResult<PutResult>.Fail(HttpStatusCode.InternalServerError, $"Error: Could not back up block {blockName} before moving it: {errorMessage}");
          }
          existing.Delete();
        }

        errorMessage = Import(targetGroup, blockName, source.Format, source.Content, source.MultiLingualText, out imported, out messages);
        if (errorMessage != null) {
          if (backupXml != null) {
            string restoreError = Import(EnsureBlockGroup(plcBlockGroup, existingPath), "_backup_" + blockName, FormatXml, backupXml, null, out _, out _);
            errorMessage += restoreError == null
              ? " The original block was restored."
              : $" Restoring the original block failed: {restoreError}";
          }
          return ItemResult<PutResult>.Fail(HttpStatusCode.InternalServerError, errorMessage);
        }
      }
      if (imported == null) {
        return ItemResult<PutResult>.Fail(HttpStatusCode.InternalServerError, $"Error: Import finished, but block {blockName} was not found afterwards.");
      }

      if (!imported.Name.Equals(blockName, StringComparison.OrdinalIgnoreCase)) {
        messages = messages.Concat(new[] { $"Imported block is named '{imported.Name}', not '{blockName}'." }).ToArray();
      }

      if (targetNumber.HasValue && imported.Number != targetNumber.Value) {
        string numberError = SetBlockNumber(imported, targetNumber.Value, existingAutoNumber ?? false);
        if (numberError != null) {
          messages = messages.Concat(new[] { $"Block number could not be set to {targetNumber.Value} (now {imported.Number}): {numberError}" }).ToArray();
        }
      }

      PutResult result = source.Files == null
        ? new PutResult()
        : new PutFileResult { Directory = source.Directory, Files = source.Files };
      result.DeviceName = deviceName;
      result.DeviceItemName = deviceItemName;
      result.PlcName = plcSoftware.Name;
      result.BlockName = imported.Name;
      result.BlockNumber = imported.Number;
      result.BlockType = imported.GetType().Name;
      result.ProgrammingLanguage = imported.ProgrammingLanguage.ToString();
      result.Path = GetBlockPath(imported);
      result.Library = cTiaLibraryHelpers.GetLibraryInfo(imported);
      result.ModifiedDate = cTiaExportHelpers.TryGetUtcAttribute(imported, "ModifiedDate");
      result.Created = existing == null;
      result.Format = source.Format;
      result.Messages = messages;
      return ItemResult<PutResult>.Ok(result);
    }

    /// <summary>
    /// Exportiert einen PLC-Baustein (gesucht über den Namen, optional in einem TIA-Ordner) in das angegebene Dateisystem-Verzeichnis.
    /// </summary>
    static private ItemResult<FileData> ExportBlockFiles(PlcSoftware plcSoftware, PlcBlockGroup plcBlockGroup, string deviceName, string deviceItemName, string blockName, string directory, string[] tiaPath) {
      PlcBlockGroup searchGroup = plcBlockGroup;
      if (tiaPath != null && tiaPath.Length > 0) {
        searchGroup = ResolveGroup<PlcBlockGroup>(plcBlockGroup, tiaPath, g => g.Groups, g => g.Name, out _);
        if (searchGroup == null) {
          return ItemResult<FileData>.Fail(HttpStatusCode.NotFound, $"Error: Block folder '{string.Join("/", tiaPath)}' not found in PLC software {plcSoftware.Name}.");
        }
      }
      PlcBlock block = cTiaFindHelpers.FindBlock(searchGroup, blockName);
      if (block == null) {
        string where = tiaPath != null && tiaPath.Length > 0 ? $" in folder '{string.Join("/", tiaPath)}'" : "";
        return ItemResult<FileData>.Fail(HttpStatusCode.NotFound, $"Error: Block with name {blockName} not found{where} in PLC software {plcSoftware.Name}.");
      }
      return ExportBlockFiles(plcSoftware, block, deviceName, deviceItemName, directory);
    }

    /// <summary>
    /// Exportiert einen PLC-Baustein in Dateien in das angegebene Dateisystem-Verzeichnis.
    /// </summary>
    static private ItemResult<FileData> ExportBlockFiles(PlcSoftware plcSoftware, PlcBlock block, string deviceName, string deviceItemName, string directory) {
      string[] blockPath = GetBlockPath(block);
      string errorMessage = ExportToDirectory(block, block.Name, directory, out string format, out string[] files);
      if (errorMessage != null) {
        return ItemResult<FileData>.Fail(HttpStatusCode.InternalServerError, errorMessage);
      }

      return ItemResult<FileData>.Ok(new FileData {
        DeviceName = deviceName,
        DeviceItemName = deviceItemName,
        PlcName = plcSoftware.Name,
        BlockName = block.Name,
        BlockNumber = block.Number,
        BlockType = block.GetType().Name,
        ProgrammingLanguage = block.ProgrammingLanguage.ToString(),
        Path = blockPath,
        Library = cTiaLibraryHelpers.GetLibraryInfo(block),
        ModifiedDate = cTiaExportHelpers.TryGetUtcAttribute(block, "ModifiedDate"),
        Format = format,
        Directory = directory,
        Files = files
      });
    }

    /// <summary>
    /// Liefert die Bausteine eines Ordners, optional mit allen Unterordnern.
    /// </summary>
    static private IEnumerable<PlcBlock> EnumerateBlocks(PlcBlockGroup group, bool recursive) {
      foreach (PlcBlock block in group.Blocks) {
        yield return block;
      }
      if (recursive) {
        foreach (PlcBlockUserGroup userGroup in group.Groups) {
          foreach (PlcBlock block in EnumerateBlocks(userGroup, true)) {
            yield return block;
          }
        }
      }
    }

    /// <summary>
    /// Liest oder ändert Know-how- und Schreibschutz eines Bausteins.
    /// Schreibschutz nutzt PlcBlockWriteProtectionProvider (ab V21); fehlt der Dienst, bleibt der Status Unavailable.
    /// </summary>
    [RestRoute(BlockRoutes.Protection, "POST")]
    static public string Protection(HttpListenerContext context) {
      string processIdStr = context.Request.QueryString["processId"];
      string projectName = context.Request.QueryString["projectName"];
      string blockName = context.Request.QueryString["blockName"];
      string deviceName = context.Request.QueryString["deviceName"];
      string deviceItemName = context.Request.QueryString["deviceItemName"];
      if (string.IsNullOrWhiteSpace(blockName)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: blockName must be provided.");
      }
      ProtectionRequest request;
      try {
        request = ReadBody<ProtectionRequest>(context);
      } catch (Exception ex) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, $"Error: Invalid request body: {ex.Message}");
      }
      if (request == null || string.IsNullOrWhiteSpace(request.Kind) || string.IsNullOrWhiteSpace(request.Action)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: Kind (Write or KnowHow) and Action are required.");
      }
      try {
        var payload = TiaConnectionManager.Instance.ExecuteWithProject(context, processIdStr, projectName, project => {
          string errorMessage = cTiaProject.GetPlcSystemBlockGroup(project, deviceName, deviceItemName, out PlcSoftware plcSoftware, out PlcBlockGroup plcBlockGroup);
          if (errorMessage != null) {
            throw new InvalidOperationException(errorMessage);
          }
          PlcBlock block = cTiaFindHelpers.FindBlock(plcBlockGroup, blockName);
          if (block == null) {
            throw new InvalidOperationException($"Error: Block with name {blockName} not found in PLC software {plcSoftware.Name}.");
          }
          ApplyProtection(block, request);
          return new {
            DeviceName = deviceName,
            DeviceItemName = deviceItemName,
            PlcName = plcSoftware.Name,
            BlockName = block.Name,
            Facts = BuildFacts(block)
          };
        });
        context.Response.ContentType = "application/json";
        return JsonConvert.SerializeObject(payload);
      } catch (TiaProjectNotFoundException ex) {
        return ErrorResponse(context, HttpStatusCode.NotFound, $"Error: {ex.Message}");
      } catch (Exception ex) {
        return ErrorResponse(context, HttpStatusCode.InternalServerError, $"Error: {ex.Message}");
      }
    }

    static void ApplyProtection(PlcBlock block, ProtectionRequest request) {
      string action = request.Action.Trim();
      if (string.Equals(action, "Status", StringComparison.OrdinalIgnoreCase)) {
        return;
      }
      bool knowHow = string.Equals(request.Kind, "KnowHow", StringComparison.OrdinalIgnoreCase);
      bool write = string.Equals(request.Kind, "Write", StringComparison.OrdinalIgnoreCase);
      if (!knowHow && !write) {
        throw new InvalidOperationException("Error: Kind must be Write or KnowHow.");
      }
      string typeName = knowHow
        ? "Siemens.Engineering.SW.Blocks.PlcBlockProtectionProvider"
        : "Siemens.Engineering.SW.Blocks.PlcBlockWriteProtectionProvider";
      object provider = BlockService(block, typeName);
      if (provider == null) {
        throw new InvalidOperationException($"Error: {typeName} is not available on this Openness version.");
      }
      if (string.Equals(action, "Define", StringComparison.OrdinalIgnoreCase)) {
        InvokeProtection(provider, "Define", request.Password, null);
      } else if (string.Equals(action, "Protect", StringComparison.OrdinalIgnoreCase)) {
        InvokeProtection(provider, "Protect", request.Password, null);
      } else if (string.Equals(action, "Unprotect", StringComparison.OrdinalIgnoreCase)) {
        InvokeProtection(provider, "Unprotect", request.Password, null);
      } else if (string.Equals(action, "Change", StringComparison.OrdinalIgnoreCase)) {
        InvokeProtection(provider, "Change", request.Password, request.NewPassword);
      } else {
        throw new InvalidOperationException("Error: Action must be Status, Define, Protect, Unprotect or Change.");
      }
    }

    static void InvokeProtection(object provider, string methodName, string password, string newPassword) {
      MethodInfo method = provider.GetType().GetMethods().FirstOrDefault(m => m.Name == methodName);
      if (method == null) {
        throw new InvalidOperationException($"Error: {provider.GetType().Name} has no {methodName} method.");
      }
      ParameterInfo[] parameters = method.GetParameters();
      object[] args;
      if (parameters.Length == 1) {
        args = new object[] { ToSecure(password) };
      } else if (parameters.Length == 2) {
        args = new object[] { ToSecure(password), ToSecure(newPassword) };
      } else {
        throw new InvalidOperationException($"Error: {methodName} signature is not supported.");
      }
      if (password == null || (parameters.Length == 2 && newPassword == null)) {
        throw new InvalidOperationException("Error: Password is required for this action.");
      }
      method.Invoke(provider, args);
    }

    static SecureString ToSecure(string password) {
      var secure = new SecureString();
      if (password != null) {
        foreach (char c in password) {
          secure.AppendChar(c);
        }
      }
      secure.MakeReadOnly();
      return secure;
    }

    static object BlockService(PlcBlock block, string fullName) {
      Type type = null;
      foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies()) {
        type = assembly.GetType(fullName, false);
        if (type != null) {
          break;
        }
      }
      if (type == null) {
        return null;
      }
      MethodInfo open = block.GetType().GetMethods()
        .FirstOrDefault(m => m.Name == "GetService" && m.IsGenericMethodDefinition && m.GetParameters().Length == 0);
      if (open == null) {
        return null;
      }
      try {
        return open.MakeGenericMethod(type).Invoke(block, null);
      } catch {
        return null;
      }
    }

    static BlockFacts BuildFacts(PlcBlock block) {
      object write = BlockService(block, "Siemens.Engineering.SW.Blocks.PlcBlockWriteProtectionProvider");
      string writeState = "Unavailable";
      if (write != null) {
        bool defined = Equals(write.GetType().GetProperty("IsDefined")?.GetValue(write), true);
        bool protect = Equals(write.GetType().GetProperty("IsProtected")?.GetValue(write), true);
        writeState = !defined ? "Undefined" : protect ? "Protected" : "Unprotected";
      }
      return new BlockFacts {
        IsKnowHowProtected = block.IsKnowHowProtected,
        IsConsistent = block.IsConsistent,
        AutoNumber = block.AutoNumber,
        HeaderAuthor = block.HeaderAuthor,
        HeaderFamily = block.HeaderFamily,
        HeaderName = block.HeaderName,
        HeaderVersion = block.HeaderVersion == null ? null : block.HeaderVersion.ToString(),
        MemoryLayout = block.MemoryLayout.ToString(),
        LoadMemoryLength = LongProperty(block, "LoadMemoryLength"),
        WorkMemoryLength = LongProperty(block, "WorkMemoryLength"),
        WriteProtection = writeState
      };
    }

    static long LongProperty(PlcBlock block, string name) {
      PropertyInfo property = block.GetType().GetProperty(name);
      if (property == null) {
        return 0;
      }
      object value = property.GetValue(block);
      return value == null ? 0 : Convert.ToInt64(value);
    }

    /// <summary>
    /// Passt die Startwerte von Variablen eines Datenbausteins an (HTTP PATCH).
    /// </summary>
    /// <param name="context">HTTP-Anfrage-Kontext</param>
    /// <query name="processId">Prozess-ID des TIA-Projekts</query>
    /// <query name="projectName">Name des TIA-Projekts</query>
    /// <query name="blockName">Name des Datenbausteins</query>
    /// <query name="deviceName">Name der PLC-Station (DeviceName aus /api/plc/devices/list)</query>
    /// <query name="deviceItemName">Name der CPU/des Geräteelements (DeviceItemName aus /api/plc/devices/list)</query>
    /// <body>PatchRequest mit der Liste der neuen Startwerte</body>
    /// <returns>JSON-String mit PatchResult oder Fehlermeldung</returns>
    [RestRoute(BlockRoutes.Patch, "PATCH")]
    static public string Patch(HttpListenerContext context) {
      string processIdStr = context.Request.QueryString["processId"];
      string projectName = context.Request.QueryString["projectName"];
      string blockName = context.Request.QueryString["blockName"];
      string deviceName = context.Request.QueryString["deviceName"];
      string deviceItemName = context.Request.QueryString["deviceItemName"];

      if (string.IsNullOrWhiteSpace(blockName)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: blockName must be provided.");
      }

      PatchRequest request;
      try {
        request = ReadBody<PatchRequest>(context);
      } catch (Exception ex) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, $"Error: Invalid request body: {ex.Message}");
      }
      if (request == null || request.StartValues == null || request.StartValues.Count == 0) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: Request body must contain at least one entry in StartValues.");
      }
      if (request.StartValues.Any(sv => sv == null || string.IsNullOrWhiteSpace(sv.Member) || sv.Value == null)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: Every StartValues entry needs Member and Value.");
      }

      try {
        var retValue = TiaConnectionManager.Instance.ExecuteWithProject(context, processIdStr, projectName, project => {
          var errorMessage = cTiaProject.GetPlcSystemBlockGroup(project, deviceName, deviceItemName, out PlcSoftware plcSoftware, out PlcBlockGroup plcBlockGroup);
          if (errorMessage != null) {
            return ErrorResponse(context, HttpStatusCode.NotFound, errorMessage);
          }

          PlcBlock block = cTiaFindHelpers.FindBlock(plcBlockGroup, blockName);
          if (block == null) {
            return ErrorResponse(context, HttpStatusCode.NotFound, $"Error: Block with name {blockName} not found in PLC software {plcSoftware.Name}.");
          }
          if (!(block is DataBlock dataBlock)) {
            return ErrorResponse(context, HttpStatusCode.BadRequest, $"Error: Block {blockName} is a {block.GetType().Name}; start values can only be changed in data blocks.");
          }
          if (block.IsKnowHowProtected) {
            return ErrorResponse(context, HttpStatusCode.Conflict, $"Error: Block {blockName} is know-how-protected.");
          }

          MemberComposition members = dataBlock.Interface?.Members;
          var resolved = new List<KeyValuePair<StartValueUpdate, Member>>();
          var missing = new List<string>();
          foreach (StartValueUpdate update in request.StartValues) {
            Member member = FindMember(members, update.Member, out string notFoundReason);
            if (member == null) {
              missing.Add($"{update.Member} ({notFoundReason})");
            } else {
              resolved.Add(new KeyValuePair<StartValueUpdate, Member>(update, member));
            }
          }
          if (missing.Count > 0) {
            return ErrorResponse(context, HttpStatusCode.NotFound, $"Error: Members not found in block {blockName}: {string.Join(", ", missing)}. No start values were changed.");
          }

          var changes = new List<StartValueChange>();
          foreach (var pair in resolved) {
            var change = new StartValueChange {
              Member = pair.Key.Member,
              NewValue = pair.Key.Value
            };
            try {
              change.OldValue = pair.Value.GetAttribute("StartValue")?.ToString();
              pair.Value.SetAttribute("StartValue", pair.Key.Value);
            } catch (Exception ex) {
              change.Error = ex.Message;
            }
            changes.Add(change);
          }

          var result = new PatchResult {
            DeviceName = deviceName,
            DeviceItemName = deviceItemName,
            PlcName = plcSoftware.Name,
            BlockName = block.Name,
            BlockNumber = block.Number,
            BlockType = block.GetType().Name,
            Changes = changes
          };

          if (changes.Any(c => c.Error != null)) {
            context.Response.StatusCode = (int)HttpStatusCode.BadRequest;
          }
          context.Response.ContentType = "application/json";
          return JsonConvert.SerializeObject(result);
        });
        return retValue;
      } catch (Siemens.Engineering.EngineeringObjectDisposedException ex) {
        Console.Error.WriteLine($"TIA session disposed: {ex.Message}");
        context.Response.StatusCode = (int)HttpStatusCode.ServiceUnavailable;
        context.Response.ContentType = "text/plain";
        return "Error: TIA session unavailable. Please re-open TIA Portal.";
      } catch (Exception ex) {
        Console.Error.WriteLine($"Error accessing TIA project: {ex.Message}");
        context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
        context.Response.ContentType = "text/plain";
        return $"Error accessing TIA project: {ex.Message}";
      }
    }

    /// <summary>
    /// Verwirft die In-Test-Version des Bibliothekstyps eines PLC-Bausteins (HTTP POST).
    /// Die Instanzen fallen auf die zuletzt freigegebene Version zurück.
    /// </summary>
    /// <param name="context">HTTP-Anfrage-Kontext</param>
    /// <query name="processId">Prozess-ID des TIA-Projekts</query>
    /// <query name="projectName">Name des TIA-Projekts</query>
    /// <query name="blockName">Name des PLC-Bausteins (Instanz des Bibliothekstyps)</query>
    /// <query name="deviceName">Name der PLC-Station (DeviceName aus /api/plc/devices/list)</query>
    /// <query name="deviceItemName">Name der CPU/des Geräteelements (DeviceItemName aus /api/plc/devices/list)</query>
    /// <returns>JSON-String mit DiscardTypeVersionResult oder Fehlermeldung</returns>
    [RestRoute(BlockRoutes.DiscardTypeVersion, "POST")]
    static public string DiscardTypeVersion(HttpListenerContext context) {
      string processIdStr = context.Request.QueryString["processId"];
      string projectName = context.Request.QueryString["projectName"];
      string blockName = context.Request.QueryString["blockName"];
      string deviceName = context.Request.QueryString["deviceName"];
      string deviceItemName = context.Request.QueryString["deviceItemName"];

      try {
        var retValue = TiaConnectionManager.Instance.ExecuteWithProject(context, processIdStr, projectName, project => {
          var errorMessage = cTiaProject.GetPlcSystemBlockGroup(project, deviceName, deviceItemName, out PlcSoftware plcSoftware, out PlcBlockGroup plcBlockGroup);
          if (errorMessage != null) {
            return ErrorResponse(context, HttpStatusCode.NotFound, errorMessage);
          }

          PlcBlock block = cTiaFindHelpers.FindBlock(plcBlockGroup, blockName);
          if (block == null) {
            return ErrorResponse(context, HttpStatusCode.NotFound, $"Error: Block with name {blockName} not found in PLC software {plcSoftware.Name}.");
          }
          LibraryTypeInstanceInfo instanceInfo = cTiaLibraryHelpers.GetInstanceInfo(block);
          if (instanceInfo == null) {
            return ErrorResponse(context, HttpStatusCode.BadRequest, $"Error: Block {blockName} is not connected to a library type.");
          }
          LibraryTypeVersion version = instanceInfo.LibraryTypeVersion;
          if (version.State != LibraryTypeVersionState.InWork) {
            return ErrorResponse(context, HttpStatusCode.Conflict, $"Error: Block {blockName} is connected to released {cTiaLibraryHelpers.Describe(version)}; there is no in-test version to discard.");
          }

          string discardedVersion = version.VersionNumber?.ToString();
          try {
            version.Discard();
          } catch (Exception ex) {
            return ErrorResponse(context, HttpStatusCode.InternalServerError, $"Error: Discarding {cTiaLibraryHelpers.Describe(version)} failed: {ex.Message}");
          }

          PlcBlock current = cTiaFindHelpers.FindBlock(plcBlockGroup, blockName);
          var result = new DiscardTypeVersionResult {
            DeviceName = deviceName,
            DeviceItemName = deviceItemName,
            PlcName = plcSoftware.Name,
            BlockName = current?.Name ?? blockName,
            BlockNumber = current?.Number ?? 0,
            BlockType = current?.GetType().Name,
            ProgrammingLanguage = current?.ProgrammingLanguage.ToString(),
            Path = current != null ? GetBlockPath(current) : null,
            Library = cTiaLibraryHelpers.GetLibraryInfo(current),
            DiscardedVersion = discardedVersion
          };

          context.Response.ContentType = "application/json";
          return JsonConvert.SerializeObject(result);
        });
        return retValue;
      } catch (Siemens.Engineering.EngineeringObjectDisposedException ex) {
        Console.Error.WriteLine($"TIA session disposed: {ex.Message}");
        context.Response.StatusCode = (int)HttpStatusCode.ServiceUnavailable;
        context.Response.ContentType = "text/plain";
        return "Error: TIA session unavailable. Please re-open TIA Portal.";
      } catch (Exception ex) {
        Console.Error.WriteLine($"Error accessing TIA project: {ex.Message}");
        context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
        context.Response.ContentType = "text/plain";
        return $"Error accessing TIA project: {ex.Message}";
      }
    }

    /// <summary>
    /// Überprüft für jeden gefundenen ProgrammingLanguage einen Beispielbaustein auf SD- und XML-Export.
    /// </summary>
    /// <param name="context">HTTP-Anfrage-Kontext</param>
    /// <query name="processId">Prozess-ID des TIA-Projekts</query>
    /// <query name="projectName">Name des TIA-Projekts</query>
    /// <returns>JSON-String mit der Liste der Export-Fähigkeiten oder Fehlermeldung</returns>
    [RestRoute(BlockRoutes.ListExportCapabilities)]
    static public string ListExportCapabilities(HttpListenerContext context) {
      string processIdStr = context.Request.QueryString["processId"];
      string projectName = context.Request.QueryString["projectName"];

      try {
        var retValue = TiaConnectionManager.Instance.ExecuteWithProject(context, processIdStr, projectName, project => {
          // Erneute Prüfung und Cache-Aktualisierung (auch nach DLL-/Versionswechsel)
          var results = ExportCapabilityStore.Refresh(project);
          context.Response.ContentType = "application/json";
          return JsonConvert.SerializeObject(results);
        });
        return retValue;
      } catch (Siemens.Engineering.EngineeringObjectDisposedException ex) {
        Console.Error.WriteLine($"TIA session disposed: {ex.Message}");
        context.Response.StatusCode = (int)HttpStatusCode.ServiceUnavailable;
        context.Response.ContentType = "text/plain";
        return "Error: TIA session unavailable. Please re-open TIA Portal.";
      } catch (Exception ex) {
        Console.Error.WriteLine($"Error probing export capabilities: {ex.Message}");
        context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
        context.Response.ContentType = "text/plain";
        return $"Error probing export capabilities: {ex.Message}";
      }
    }

    #region Hilfsmethoden für TIA Openness Objektstruktur

    /// <summary>
    /// Durchsucht die Ordnerstruktur eines PLC-Block-Groups rekursiv nach Bausteinen und fügt die gefundenen Informationen in eine Liste ein.
    /// </summary>
    static private List<Info> GetAll(PlcBlockGroup group, string[] filterTypes, string[] filterLanguages, string[] path) {
      var blocks = new List<Info>();
      foreach (var block in group.Blocks) {
        string blockType = block.GetType().Name;
        if (filterTypes != null && !filterTypes.Contains(blockType, StringComparer.OrdinalIgnoreCase)) {
          continue;
        }
        string language = block.ProgrammingLanguage.ToString();
        if (filterLanguages != null && !filterLanguages.Contains(language, StringComparer.OrdinalIgnoreCase)) {
          continue;
        }
        blocks.Add(new Info {
          BlockName = block.Name,
          BlockNumber = block.Number,
          BlockType = blockType,
          ProgrammingLanguage = language,
          Path = path,
          Library = cTiaLibraryHelpers.GetLibraryInfo(block),
          ModifiedDate = cTiaExportHelpers.TryGetUtcAttribute(block, "ModifiedDate"),
          Facts = BuildFacts(block)
        });
      }
      foreach (var userGroup in group.Groups) {
        string[] newPath = path.Concat(new string[] { userGroup.Name }).ToArray();
        blocks.AddRange(GetAll(userGroup, filterTypes, filterLanguages, newPath));
      }
      return blocks;
    }

    /// <summary>
    /// Ermittelt den Ordnerpfad eines PLC-Bausteins innerhalb der Bausteinordner.
    /// </summary>
    /// <param name="block">PLC-Baustein</param>
    /// <returns>Namen der Benutzerordner vom Wurzelordner bis zum Baustein; leer, wenn der Baustein im Wurzelordner liegt</returns>
    static internal string[] GetBlockPath(PlcBlock block) {
      var path = new List<string>();
      IEngineeringObject current = block.Parent;
      while (current != null && !(current is PlcBlockSystemGroup)) {
        if (current is PlcBlockUserGroup userGroup) {
          path.Insert(0, userGroup.Name);
        }
        current = current.Parent;
      }
      return path.ToArray();
    }

    /// <summary>
    /// Setzt die Nummer eines PLC-Bausteins. Dafür wird die automatische Nummernvergabe kurz abgeschaltet.
    /// </summary>
    /// <param name="block">PLC-Baustein</param>
    /// <param name="number">Gewünschte Bausteinnummer</param>
    /// <param name="autoNumber">Gewünschter Zustand der automatischen Nummernvergabe danach</param>
    /// <returns>Fehlermeldung oder null bei Erfolg</returns>
    static private string SetBlockNumber(PlcBlock block, int number, bool autoNumber) {
      try {
        block.AutoNumber = false;
        block.Number = number;
        if (autoNumber) {
          block.AutoNumber = true;
        }
        return null;
      } catch (Exception ex) {
        return ex.Message;
      }
    }

    /// <summary>
    /// Liefert den Bausteinordner zum angegebenen Pfad und legt fehlende Ordner an.
    /// </summary>
    /// <param name="root">Wurzelordner der PLC-Bausteine</param>
    /// <param name="path">Namen der Benutzerordner vom Wurzelordner aus</param>
    /// <returns>Zielordner</returns>
    static private PlcBlockGroup EnsureBlockGroup(PlcBlockGroup root, string[] path) {
      PlcBlockGroup group = root;
      foreach (string name in path) {
        group = (PlcBlockGroup)group.Groups.Find(name) ?? group.Groups.Create(name);
      }
      return group;
    }

    /// <summary>
    /// Importiert einen PLC-Baustein als SD-Dokument oder XML in einen Bausteinordner.
    /// Bestehende Bausteine gleichen Namens im Ordner werden überschrieben.
    /// </summary>
    /// <param name="group">Zielordner</param>
    /// <param name="fileName">Basisname der temporären Importdatei</param>
    /// <param name="format">FormatSd oder FormatXml</param>
    /// <param name="content">Inhalt des .s7dcl- bzw. XML-Dokuments</param>
    /// <param name="multiLingualText">Optionaler Inhalt der .s7res-Datei (nur SD)</param>
    /// <param name="block">Out-Parameter für den importierten Baustein</param>
    /// <param name="messages">Out-Parameter für die Meldungen des Imports</param>
    /// <returns>Fehlermeldung oder null bei Erfolg</returns>
    static private string Import(PlcBlockGroup group, string fileName, string format, string content, string multiLingualText, out PlcBlock block, out string[] messages) {
      block = null;
      messages = new string[0];
      string safeName = cTiaExportHelpers.SanitizeFileName(fileName);
      DirectoryInfo importDir = cTiaExportHelpers.EnsureImportDirectory();
      try {
        cTiaExportHelpers.TryDeleteExportedDocument(importDir.FullName, safeName);
        WriteImportDocuments(importDir, safeName, format, content, multiLingualText);

        if (format == FormatSd) {
          DocumentImportResultForBlocks result = group.Blocks.ImportFromDocuments(importDir, safeName, ImportDocumentOptions.Override);
          if (result == null || result.State == DocumentResultState.Failure) {
            return "ImportFromDocuments failed: " + cTiaExportHelpers.FormatImportMessages(result);
          }
          messages = cTiaExportHelpers.GetMessages(result.Messages);
          block = result.ImportedPlcBlocks?.FirstOrDefault();
        } else {
          IList<PlcBlock> imported = group.Blocks.Import(new FileInfo(Path.Combine(importDir.FullName, safeName + ".xml")), ImportOptions.Override);
          block = imported?.FirstOrDefault();
        }
        return null;
      } catch (Exception ex) {
        return "Import failed: " + ex.Message;
      } finally {
        cTiaExportHelpers.TryDeleteExportedDocument(importDir.FullName, safeName);
      }
    }

    /// <summary>
    /// Schreibt den Import-Inhalt als .s7dcl/.s7res (SD) bzw. .xml (XML) in ein Verzeichnis.
    /// </summary>
    static internal void WriteImportDocuments(DirectoryInfo directory, string safeName, string format, string content, string multiLingualText) {
      var encoding = new UTF8Encoding(false);
      if (format == FormatSd) {
        File.WriteAllText(Path.Combine(directory.FullName, safeName + ".s7dcl"), content, encoding);
        if (!string.IsNullOrEmpty(multiLingualText)) {
          File.WriteAllText(Path.Combine(directory.FullName, safeName + ".s7res"), multiLingualText, encoding);
        }
      } else {
        File.WriteAllText(Path.Combine(directory.FullName, safeName + ".xml"), content, encoding);
      }
    }

    /// <summary>
    /// Schreibt den Inhalt einer Instanz eines Bibliothekstyps als In-Test-Version in den Typ (optional mit Freigabe).
    /// Die Testinstanz bleibt in ihrem Ordner.
    /// </summary>
    /// <param name="block">Bestehende Instanz des Bibliothekstyps</param>
    /// <param name="instanceInfo">Bibliotheksverbindung der Instanz</param>
    /// <param name="blockName">Name des PLC-Bausteins</param>
    /// <param name="source">Import-Inhalt</param>
    /// <param name="library">Bibliotheksoptionen (InTest oder Release)</param>
    /// <param name="messages">Out-Parameter mit den Meldungen der einzelnen Schritte</param>
    /// <returns>Fehlermeldung oder null bei Erfolg</returns>
    static private string ImportTypeVersion(PlcBlock block, LibraryTypeInstanceInfo instanceInfo, string blockName, ImportSource source, LibraryWriteOptions library, out string[] messages) {
      messages = new string[0];
      string safeName = cTiaExportHelpers.SanitizeFileName(blockName);
      DirectoryInfo importDir = cTiaExportHelpers.EnsureImportDirectory();
      try {
        cTiaExportHelpers.TryDeleteExportedDocument(importDir.FullName, safeName);
        WriteImportDocuments(importDir, safeName, source.Format, source.Content, source.MultiLingualText);
        return cTiaLibraryHelpers.WriteTypeVersion(instanceInfo, block.Parent, importDir, safeName, library, out messages);
      } catch (Exception ex) {
        return "Error: Writing library type version failed: " + ex.Message;
      } finally {
        cTiaExportHelpers.TryDeleteExportedDocument(importDir.FullName, safeName);
      }
    }

    /// <summary>
    /// Hängt Meldungen an eine Fehlermeldung an (leer, wenn es keine gibt).
    /// </summary>
    static internal string FormatMessages(string[] messages) {
      return messages == null || messages.Length == 0 ? "" : " Steps: " + string.Join(" | ", messages);
    }

    /// <summary>
    /// Dateiendungen, die beim Export eines Bausteins in Dateien entstehen können.
    /// </summary>
    static private readonly string[] BlockFileExtensions = { ".s7dcl", ".s7res", ".xml" };

    /// <summary>
    /// Liefert den Inhalt für den Import, sobald der Zielordner des Bausteins feststeht.
    /// </summary>
    /// <param name="project">TIA-Projekt</param>
    /// <param name="targetPath">Zielordner des Bausteins</param>
    /// <returns>Import-Inhalt oder Fehler</returns>
    private delegate ItemResult<ImportSource> ImportSourceLoader(ProjectBase project, PlcSoftware plcSoftware, string[] targetPath);

    /// <summary>
    /// Liest die Dateien eines PLC-Bausteins aus einem Dateisystem-Verzeichnis.
    /// Ohne Formatangabe wird das Format aus den vorhandenen Dateien abgeleitet (.s7dcl = SD, .xml = XML).
    /// </summary>
    static private ItemResult<ImportSource> LoadImportFiles(string directory, string blockName, string format) {
      return LoadImportDocuments(directory, blockName, format, "Block");
    }

    /// <summary>
    /// Liest .s7dcl/.s7res bzw. .xml eines Bausteins oder Datentyps aus einem Dateisystem-Verzeichnis und prüft den Inhalt.
    /// </summary>
    /// <param name="objectLabel">Bezeichnung für Fehlermeldungen, z. B. "Block" oder "UDT"</param>
    static internal ItemResult<ImportSource> LoadImportDocuments(string directory, string name, string format, string objectLabel) {
      string errorMessage = cTiaExportHelpers.ResolveDirectory(directory, out string fullDirectory);
      if (errorMessage != null) {
        return ItemResult<ImportSource>.Fail(HttpStatusCode.BadRequest, errorMessage);
      }

      string baseName = Path.Combine(fullDirectory, cTiaExportHelpers.SanitizeFileName(name));
      string sdFile = baseName + ".s7dcl";
      string resFile = baseName + ".s7res";
      string xmlFile = baseName + ".xml";

      if (format == null) {
        bool sdExists = File.Exists(sdFile);
        bool xmlExists = File.Exists(xmlFile);
        if (sdExists && xmlExists) {
          return ItemResult<ImportSource>.Fail(HttpStatusCode.BadRequest, $"Error: Both {sdFile} and {xmlFile} exist. Pass Format to choose one.");
        }
        format = xmlExists ? FormatXml : FormatSd;
      }

      string contentFile = format == FormatSd ? sdFile : xmlFile;
      if (!File.Exists(contentFile)) {
        return ItemResult<ImportSource>.Fail(HttpStatusCode.NotFound, $"Error: {objectLabel} file not found: {contentFile}.");
      }

      var files = new List<string> { contentFile };
      string content = File.ReadAllText(contentFile);
      string multiLingualText = null;
      if (format == FormatSd && File.Exists(resFile)) {
        multiLingualText = File.ReadAllText(resFile);
        files.Add(resFile);
      }

      errorMessage = ValidateImportContent(format, content, multiLingualText);
      if (errorMessage != null) {
        return ItemResult<ImportSource>.Fail(HttpStatusCode.BadRequest, $"{errorMessage} (files: {string.Join(", ", files)})");
      }

      return ItemResult<ImportSource>.Ok(new ImportSource {
        Format = format,
        Content = content,
        MultiLingualText = multiLingualText,
        Directory = fullDirectory,
        Files = files.ToArray()
      });
    }

    /// <summary>
    /// Exportiert einen PLC-Baustein als SD-Dokument oder XML in ein Verzeichnis.
    /// Vorhandene Dateien des Bausteins (.s7dcl, .s7res, .xml) werden vorher gelöscht.
    /// </summary>
    /// <param name="block">PLC-Baustein</param>
    /// <param name="blockName">Name des PLC-Bausteins</param>
    /// <param name="directory">Zielverzeichnis; wird bei Bedarf angelegt</param>
    /// <param name="format">Out-Parameter für das Format des Exports</param>
    /// <param name="files">Out-Parameter mit den vollständigen Pfaden der exportierten Dateien</param>
    /// <returns>Fehlermeldung oder null bei Erfolg</returns>
    static private string ExportToDirectory(PlcBlock block, string blockName, string directory, out string format, out string[] files) {
      format = null;
      files = null;
      if (block.IsKnowHowProtected) {
        return "Error exporting block " + blockName + ": block is know-how-protected";
      }

      string safeName = cTiaExportHelpers.SanitizeFileName(blockName);
      try {
        Directory.CreateDirectory(directory);
        // Openness prüft DirectoryInfo.ToString(); das DirectoryInfo aus CreateDirectory liefert dort nur den Ordnernamen.
        var exportDir = new DirectoryInfo(directory);
        cTiaExportHelpers.DeleteFiles(exportDir.FullName, safeName, BlockFileExtensions);

        if (BlockIsDocument(block, blockName)) {
          DocumentExportResult result = block.ExportAsDocuments(exportDir, safeName);
          if (result == null || result.State != DocumentResultState.Success) {
            return "ExportAsDocuments failed: " + cTiaExportHelpers.FormatExportMessages(result);
          }
          format = FormatSd;
        } else {
          block.Export(new FileInfo(Path.Combine(exportDir.FullName, safeName + ".xml")), ExportOptions.WithDefaults);
          format = FormatXml;
        }

        files = BlockFileExtensions
          .Select(extension => Path.Combine(exportDir.FullName, safeName + extension))
          .Where(File.Exists)
          .ToArray();
        if (files.Length == 0) {
          return $"Export failed: no file was written to {exportDir.FullName}.";
        }
        return null;
      } catch (Exception ex) {
        return "Export failed: " + ex.Message;
      }
    }

    /// <summary>
    /// Sucht eine Variable im Interface eines Datenbausteins anhand ihres Pfads.
    /// Unterstützt Strukturen ("Motor.Scale.Min"), Arrays ("Motor.Diag[2]", mehrdimensional "Matrix[1,2]")
    /// und beliebige Verschachtelungen ("Motor.Params[1].Scale.Mins[1].Value").
    /// Openness führt alle Variablen flach in der obersten Member-Ebene; Array-Elemente stehen dort
    /// unter ihrem Array mit wiederholtem Namen ("Motor.Diag.Diag[2]").
    /// </summary>
    /// <param name="members">Wurzel-Member des Datenbausteins</param>
    /// <param name="memberPath">Pfad der Variable</param>
    /// <param name="notFoundReason">Out-Parameter mit der Stelle, an der die Suche gescheitert ist, und den dort vorhandenen Namen</param>
    /// <returns>Gefundene Variable oder null</returns>
    static private Member FindMember(MemberComposition members, string memberPath, out string notFoundReason) {
      notFoundReason = null;
      if (members == null) {
        notFoundReason = "data block has no interface members";
        return null;
      }
      if (string.IsNullOrWhiteSpace(memberPath)) {
        notFoundReason = "empty path";
        return null;
      }
      string path = memberPath.Replace("\"", "").Trim();

      List<string> segments = SplitMemberPath(path);
      if (segments == null) {
        notFoundReason = "invalid path syntax";
        return null;
      }

      Member member = FindMemberByName(members, ToOpennessMemberPath(segments)) ?? TryFindMember(members, path);
      if (member == null) {
        notFoundReason = DescribeMissingMember(members, segments);
      }
      return member;
    }

    /// <summary>
    /// Wandelt Pfadsegmente in die Openness-Schreibweise um ("Params[1].Value" → "Params.Params[1].Value").
    /// </summary>
    static private string ToOpennessMemberPath(IEnumerable<string> segments) {
      var parts = new List<string>();
      foreach (string segment in segments) {
        int bracket = segment.IndexOf('[');
        if (bracket > 0) {
          parts.Add(segment.Substring(0, bracket));
        }
        parts.Add(segment);
      }
      return string.Join(".", parts);
    }

    /// <summary>
    /// Beschreibt, an welchem Pfadsegment die Suche gescheitert ist, inklusive der dort vorhandenen Namen.
    /// </summary>
    static private string DescribeMissingMember(MemberComposition members, List<string> segments) {
      var names = new List<string>();
      try {
        foreach (Member member in members) {
          names.Add(member.Name);
        }
      } catch {
      }
      var nameSet = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);

      int found = 0;
      for (int i = segments.Count - 1; i > 0; i--) {
        if (nameSet.Contains(ToOpennessMemberPath(segments.Take(i)))) {
          found = i;
          break;
        }
      }

      string missing = segments[found];
      string prefix = found == 0 ? "" : ToOpennessMemberPath(segments.Take(found)) + ".";
      string location = found == 0 ? "data block root" : $"'{string.Join(".", segments.Take(found))}'";

      int bracket = missing.IndexOf('[');
      if (bracket > 0 && nameSet.Contains(prefix + missing.Substring(0, bracket))) {
        string arrayName = missing.Substring(0, bracket);
        prefix += arrayName + ".";
        location = $"array '{string.Join(".", segments.Take(found).Concat(new[] { arrayName }))}'";
      }

      var children = names
        .Where(n => n.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && n.IndexOf('.', prefix.Length) < 0)
        .Select(n => n.Substring(prefix.Length))
        .ToList();
      return $"'{missing}' not found in {location}; available: {FormatNameList(children)}";
    }

    /// <summary>
    /// Formatiert eine Namensliste (gekürzt) für Fehlermeldungen.
    /// </summary>
    static private string FormatNameList(List<string> names, int maxCount = 15) {
      if (names.Count == 0) {
        return "(none)";
      }
      string list = string.Join(", ", names.Take(maxCount));
      return names.Count > maxCount ? $"{list}, … ({names.Count} total)" : list;
    }

    /// <summary>
    /// Zerlegt einen Variablenpfad an den Punkten außerhalb von Array-Indizes
    /// und normalisiert die Indizes ("Mins[1][2]" bzw. "Mins[ 1, 2 ]" → "Mins[1,2]").
    /// </summary>
    /// <returns>Liste der Pfadsegmente oder null bei ungültigem Pfad</returns>
    static private List<string> SplitMemberPath(string path) {
      var segments = new List<string>();
      var name = new StringBuilder();
      var indices = new List<string>();
      var index = new StringBuilder();
      bool inIndex = false;

      foreach (char c in path) {
        if (inIndex) {
          if (c == ']') {
            if (index.Length == 0) {
              return null;
            }
            indices.Add(index.ToString());
            index.Clear();
            inIndex = false;
          } else if (c == '[') {
            return null;
          } else if (!char.IsWhiteSpace(c)) {
            index.Append(c);
          }
        } else if (c == '[') {
          if (name.Length == 0) {
            return null;
          }
          inIndex = true;
        } else if (c == '.') {
          if (name.Length == 0) {
            return null;
          }
          segments.Add(BuildSegment(name.ToString().Trim(), indices));
          name.Clear();
          indices.Clear();
        } else if (c == ']') {
          return null;
        } else {
          if (indices.Count > 0) {
            return null;
          }
          name.Append(c);
        }
      }
      if (inIndex || name.Length == 0) {
        return null;
      }
      segments.Add(BuildSegment(name.ToString().Trim(), indices));
      return segments;
    }

    static private string BuildSegment(string name, List<string> indices) {
      return indices.Count == 0 ? name : name + "[" + string.Join(",", indices) + "]";
    }

    /// <summary>
    /// Sucht einen Member über Find und danach ohne Berücksichtigung der Groß-/Kleinschreibung.
    /// </summary>
    static private Member FindMemberByName(MemberComposition members, string name) {
      Member member = TryFindMember(members, name);
      if (member != null) {
        return member;
      }
      try {
        foreach (Member candidate in members) {
          if (string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase)) {
            return candidate;
          }
        }
      } catch {
      }
      return null;
    }

    static private Member TryFindMember(MemberComposition members, string name) {
      try {
        return members.Find(name);
      } catch {
        return null;
      }
    }

    /// <summary>
    /// Exportiert einen PLC-Baustein als SD-Dokument oder XML.
    /// </summary>
    /// <param name="block">PLC-Baustein</param>
    /// <param name="blockName">Name des PLC-Bausteins</param>
    /// <param name="content">Out-Parameter für den Inhalt des SD-Dokuments oder XML</param>
    /// <param name="format">Out-Parameter für das Format des Export-Ergebnisses</param>
    /// <returns>Fehlermeldung oder null bei Erfolg</returns>
    static internal string Export(PlcBlock block, string blockName, out string content, out string multiLingualText, out string format, string requestedFormat = null) {
      content = null;
      multiLingualText = null;
      format = null;

      if (block == null) {
        return "Error exporting block " + blockName + ": block is null";
      }
      if (block.IsKnowHowProtected) {
        return "Error exporting block " + blockName + ": block is know-how-protected";
      }

      string sdError = null;
      if (requestedFormat != FormatXml && BlockIsDocument(block, blockName)) {
        sdError = ExportAsDocuments(block, blockName, out content, out multiLingualText);
        if (sdError == null) {
          format = FormatSd;
          return null;
        }
        if (requestedFormat == FormatSd) {
          return sdError;
        }
      }

      string xmlError = ExportAsXml(block, blockName, out content);
      if (xmlError != null) {
        return sdError != null ? sdError + " / " + xmlError : xmlError;
      }
      multiLingualText = null;
      format = FormatXml;
      return null;
    }

    /// <summary>
    /// Prüft, ob ein PLC-Baustein als SD-Dokument exportiert werden soll.
    /// Nutzt die Capability-Prüfung (Cache); Fallback: bekannte Sprachen mit SD-Unterstützung.
    /// </summary>
    /// <param name="block">PLC-Baustein</param>
    /// <param name="blockName">Name des PLC-Bausteins</param>
    /// <returns>True, wenn der Baustein als SD-Dokument exportiert werden soll, false sonst</returns>
    static private bool BlockIsDocument(PlcBlock block, string blockName) {
      string language;
      try {
        language = block.ProgrammingLanguage.ToString();
      } catch {
        language = null;
      }
      bool? preferDocuments = ExportCapabilityStore.PreferDocuments(language);
      if (preferDocuments.HasValue) {
        return preferDocuments.Value;
      }
      switch (block.ProgrammingLanguage) {
        case ProgrammingLanguage.LAD:
        case ProgrammingLanguage.FBD:
        case ProgrammingLanguage.DB:
        case ProgrammingLanguage.SCL:
        case ProgrammingLanguage.F_LAD:
        case ProgrammingLanguage.F_FBD:
        case ProgrammingLanguage.F_DB:
          return true;
        default:
          return false;
      }
    }

    /// <summary>
    /// Liest den Inhalt eines exportierten SD-Dokuments.
    /// </summary>
    /// <param name="blockName">Name des PLC-Bausteins</param>
    /// <param name="content">Out-Parameter für den Inhalt des SD-Dokuments</param>
    /// <returns>Fehlermeldung oder null bei Erfolg</returns>
    static private string ExportAsDocuments(PlcBlock block, string blockName, out string content, out string multiLingualText) {
      content = null;
      multiLingualText = null;
      string safeName = cTiaExportHelpers.SanitizeFileName(blockName);
      DirectoryInfo exportDir = cTiaExportHelpers.EnsureExportDirectory();
      try {
        cTiaExportHelpers.TryDeleteExportedDocument(exportDir.FullName, safeName);

        DocumentExportResult result = block.ExportAsDocuments(exportDir, safeName);
        if (result != null && result.State == DocumentResultState.Success) {
          // Context File
          FileInfo exportedFile = new FileInfo(Path.Combine(exportDir.FullName, safeName + ".s7dcl"));
          if (!exportedFile.Exists) {
            return "ExportAsDocuments failed: exported document file not found.";
          }
          content = File.ReadAllText(exportedFile.FullName);

          // Multi-Lingual Text File
          exportedFile = new FileInfo(Path.Combine(exportDir.FullName, safeName + ".s7res"));
          if (exportedFile.Exists) {
            multiLingualText = File.ReadAllText(exportedFile.FullName);
          }

          return null;
        } else {
          return "ExportAsDocuments failed: " + cTiaExportHelpers.FormatExportMessages(result);
        }
      } catch (Exception ex) {
        return "ExportAsDocuments failed: " + ex.Message;
      }
    }

    /// <summary>
    /// Exportiert einen PLC-Baustein als XML.
    /// </summary>
    /// <param name="block">PLC-Baustein</param>
    /// <param name="blockName">Name des PLC-Bausteins</param>
    /// <param name="content">Out-parameter für den Inhalt des XML-Dokuments</param>
    /// <returns>Fehlermeldung oder null bei Erfolg</returns>
    static private string ExportAsXml(PlcBlock block, string blockName, out string content) {
      content = null;
      string safeName = cTiaExportHelpers.SanitizeFileName(blockName);
      DirectoryInfo exportDir = cTiaExportHelpers.EnsureExportDirectory();
      try {
        cTiaExportHelpers.TryDeleteExportedDocument(exportDir.FullName, safeName);

        FileInfo xmlFile = new FileInfo(Path.Combine(exportDir.FullName, safeName + ".xml"));
        block.Export(xmlFile, ExportOptions.WithDefaults);
        xmlFile.Refresh();
        if (!xmlFile.Exists) {
          return "ExportAsXml failed: exported XML file not found.";
        }
        content = File.ReadAllText(xmlFile.FullName);
        return null;
      } catch (Exception ex) {
        return "ExportAsXml failed: " + ex.Message;
      }
    }

    #endregion
  }
}
