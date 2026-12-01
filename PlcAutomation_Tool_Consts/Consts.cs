﻿using System;

namespace Tophinke.PlcAutomation.Tool.Consts
{
  /// <summary>
  /// Protokoll-Konstanten der REST-API. Ports, API-Key und Versionen stehen in der appsettings.json der jeweiligen App.
  /// </summary>
  public static class Network
  {
    public const string TiaRestApiKeyHeader = "X-API-Key";
    public const string RouteHealth = "/api/health";
    public const string RouteHelp = "/help";
    /// <summary>Web-Oberfläche zum Auslösen von REST-Anfragen (statische Dateien unter / und /ui/…).</summary>
    public const string RouteUi = "/";
    /// <summary>Feature-Status dieser REST-Instanz (Openness-Version / Gates).</summary>
    public const string RouteCapabilities = "/api/capabilities";
  }

  // Routen-Schema: /api/<bereich>/<funktion>; der MCP-Toolname ist derselbe Pfad mit "tia" statt "/api"
  // und "_" statt "/" bzw. "-" (z. B. /api/plc/blocks/get-file = tia_plc_blocks_get_file).

  /// <summary>
  /// Konstanten für die Projekt-Routen.
  /// </summary>
  public static class ProjectRoutes
  {
    public const string List = "/api/projects/list";
    public const string Open = "/api/projects/open";
    public const string StartPortal = "/api/projects/start-portal";
    public const string Save = "/api/projects/save";
    public const string Close = "/api/projects/close";

    /// <summary>Einzelprojekt (.ap…).</summary>
    public const string KindProject = "Project";
    /// <summary>Lokale Session eines Project-Server-Projekts (.amc…).</summary>
    public const string KindLocalSession = "LocalSession";
    public const string GraphicsList = "/api/project/graphics/list";
    public const string GraphicsCleanupDuplicates = "/api/project/graphics/cleanup-duplicates";
  }

  /// <summary>
  /// Konstanten für die PLC-Geräte-Routen.
  /// </summary>
  public static class PlcRoutes {
    public const string DevicesList = "/api/plc/devices/list";
    public const string HardwareConnectionsList = "/api/plc/hardware/connections/list";
    public const string HardwareParametersList = "/api/plc/hardware/parameters/list";
    public const string HardwareParametersGet = "/api/plc/hardware/parameters/get";
    public const string HardwareParametersPut = "/api/plc/hardware/parameters/put";
    public const string HardwareModulesList = "/api/plc/hardware/modules/list";
    public const string HardwareModulesSlots = "/api/plc/hardware/modules/slots";
    public const string HardwareModulesPlug = "/api/plc/hardware/modules/plug";
    public const string HardwareModulesMove = "/api/plc/hardware/modules/move";
    public const string HardwareModulesCopy = "/api/plc/hardware/modules/copy";
    public const string HardwareModulesDelete = "/api/plc/hardware/modules/delete";
    public const string HardwareModulesChangeType = "/api/plc/hardware/modules/change-type";
    public const string OnlineStatus = "/api/plc/online/status";
    public const string OnlineConnect = "/api/plc/online/connect";
    public const string OnlineDisconnect = "/api/plc/online/disconnect";
    public const string OnlineSnapshot = "/api/plc/online/snapshot";
    public const string OnlineCompare = "/api/plc/online/compare";
    public const string OnlineDownloadSimulation = "/api/plc/online/download-simulation";
  }

  /// <summary>
  /// Konstanten für PLCSIM-Advanced-Instanzen (Simulation Runtime API, unabhängig von der TIA-Version).
  /// </summary>
  public static class PlcSimRoutes {
    public const string InstancesList = "/api/plcsim/instances/list";
    public const string InstancesCreate = "/api/plcsim/instances/create";
    public const string InstancesPut = "/api/plcsim/instances/put";
    public const string InstancesDelete = "/api/plcsim/instances/delete";
  }

  /// <summary>
  /// Ein Katalog für Openness-Attribute: listen, lesen, schreiben. Der Kind wählt das Objekt, nicht den Parameter.
  /// </summary>
  public static class AttributeRoutes {
    public const string List = "/api/attributes/list";
    public const string Get = "/api/attributes/get";
    public const string Put = "/api/attributes/put";
  }

  /// <summary>
  /// Konstanten für Bibliotheks-Routen.
  /// </summary>
  public static class LibraryRoutes {
    public const string TypesList = "/api/library/types/list";
    public const string TypesVersions = "/api/library/types/versions";
    public const string UpdateInstances = "/api/library/types/update-instances";
    public const string GlobalList = "/api/library/global/list";
    public const string GlobalTypes = "/api/library/global/types";
    public const string MasterCopiesList = "/api/library/mastercopies/list";
    public const string MasterCopiesCreate = "/api/library/mastercopies/create";
    public const string Instantiate = "/api/library/instantiate";
    public const string UpdateCheck = "/api/library/update-check";
    public const string UpdateProject = "/api/library/update-project";
    public const string Compare = "/api/library/compare";
  }

  /// <summary>
  /// Konstanten für die Block-Routen (DB, FB, FC, OB, …).
  /// </summary>
  public static class BlockRoutes {
    public const string List = "/api/plc/blocks/list";
    public const string Get = "/api/plc/blocks/get";
    public const string GetFile = "/api/plc/blocks/get-file";
    public const string Put = "/api/plc/blocks/put";
    public const string PutFile = "/api/plc/blocks/put-file";
    public const string GetDir = "/api/plc/blocks/get-dir";
    public const string PutDir = "/api/plc/blocks/put-dir";
    public const string GetFileList = "/api/plc/blocks/get-file-list";
    public const string PutFileList = "/api/plc/blocks/put-file-list";
    public const string Patch = "/api/plc/blocks/patch";
    public const string Protection = "/api/plc/blocks/protection";
    public const string DiscardTypeVersion = "/api/plc/blocks/discard-type-version";
    public const string ListExportCapabilities = "/api/plc/blocks/list-export-capabilities";
  }

  /// <summary>
  /// Konstanten für die UDT-Routen.
  /// </summary>
  public static class UDTRoutes {
    public const string List = "/api/plc/udts/list";
    public const string Get = "/api/plc/udts/get";
    public const string Put = "/api/plc/udts/put";
    public const string GetFile = "/api/plc/udts/get-file";
    public const string PutFile = "/api/plc/udts/put-file";
    public const string GetDir = "/api/plc/udts/get-dir";
    public const string PutDir = "/api/plc/udts/put-dir";
    public const string GetFileList = "/api/plc/udts/get-file-list";
    public const string PutFileList = "/api/plc/udts/put-file-list";
    public const string DiscardTypeVersion = "/api/plc/udts/discard-type-version";
  }

  /// <summary>
  /// Konstanten für die Übersetzen-Routen.
  /// </summary>
  public static class CompileRoutes {
    public const string Item = "/api/plc/compile/item";
    public const string Plc = "/api/plc/compile/plc";
  }

  /// <summary>
  /// Konstanten für die Querverweis-Routen.
  /// </summary>
  public static class XRefRoutes {
    public const string Get = "/api/plc/xrefs/get";
  }

  /// <summary>
  /// Konstanten für die Variablentabellen-Routen.
  /// </summary>
  public static class TagTableRoutes {
    public const string List = "/api/plc/tagtables/list";
    public const string Get = "/api/plc/tagtables/get";
    public const string Put = "/api/plc/tagtables/put";
    public const string Patch = "/api/plc/tagtables/patch";
    public const string GetFile = "/api/plc/tagtables/get-file";
    public const string PutFile = "/api/plc/tagtables/put-file";
    public const string GetDir = "/api/plc/tagtables/get-dir";
    public const string PutDir = "/api/plc/tagtables/put-dir";
    public const string GetFileList = "/api/plc/tagtables/get-file-list";
    public const string PutFileList = "/api/plc/tagtables/put-file-list";
  }

  /// <summary>
  /// Konstanten für die WinCC Unified-HMI-Routen.
  /// </summary>
  public static class HmiRoutes {
    public const string DevicesList = "/api/hmi/devices/list";
    public const string TagsList = "/api/hmi/tags/list";
    public const string TagsPut = "/api/hmi/tags/put";
    public const string TagsDelete = "/api/hmi/tags/delete";
    public const string TagsGetFile = "/api/hmi/tags/get-file";
    public const string TagsPutFile = "/api/hmi/tags/put-file";
    public const string AlarmsList = "/api/hmi/alarms/list";
    public const string AlarmsPut = "/api/hmi/alarms/put";
    public const string AlarmsDelete = "/api/hmi/alarms/delete";
    public const string AlarmClassesList = "/api/hmi/alarmclasses/list";
    public const string AlarmClassesPut = "/api/hmi/alarmclasses/put";
    public const string AlarmClassesDelete = "/api/hmi/alarmclasses/delete";
    public const string LogsList = "/api/hmi/logs/list";
    public const string LogsPut = "/api/hmi/logs/put";
    public const string LogsDelete = "/api/hmi/logs/delete";
    public const string ScreensList = "/api/hmi/screens/list";
    public const string ScreenItemsList = "/api/hmi/screens/items/list";
    public const string ScreenItemsCopy = "/api/hmi/screens/items/copy";
    public const string ScreensExport = "/api/hmi/screens/export";
    public const string TextListsList = "/api/hmi/textlists/list";
    public const string TextListsExport = "/api/hmi/textlists/export";
    public const string TextListsImport = "/api/hmi/textlists/import";
    public const string GraphicListsList = "/api/hmi/graphiclists/list";
    public const string GraphicListsExport = "/api/hmi/graphiclists/export";
    public const string GraphicListsImport = "/api/hmi/graphiclists/import";
  }

  /// <summary>
  /// Konstanten für die Melde-/Message-Routen.
  /// </summary>
  public static class MessageRoutes {
    public const string List = "/api/topctrl/plc/messages/list";
    public const string GetFile = "/api/topctrl/plc/messages/get-file";
    public const string HmiSync = "/api/topctrl/hmi/messages/sync";
  }
}
