using System;
using System.Collections.Generic;
using System.Text;
using Tophinke.PlcAutomation.Tool.Types.PLC.FileBatch;
using Tophinke.PlcAutomation.Tool.Types.PLC.Library;

namespace Tophinke.PlcAutomation.Tool.Types.PLC.Block {
  /// <summary>
  /// Bausteine einer PLC-Software (Ergebnis der List-Funktion).
  /// </summary>
  public class PlcList {
    public string DeviceName { get; set; }     // z. B. "PLC_1" (Ebene 1: Device)
    public string DeviceItemName { get; set; } // z. B. "CPU 1516-3 PN/DP" (Ebene 2: DeviceItem)
    public string PlcName { get; set; }        // z. B. "PLC_1" (PlcSoftware)
    public List<Info> Blocks { get; set; }
  }

  public class Info {
    public string BlockName { get; set; }      // z. B. "MotorData"
    public int BlockNumber { get; set; }       // z. B. 10
    public string BlockType { get; set; }      // z. B. "GlobalDB"
    public string ProgrammingLanguage { get; set; } // z. B. "LAD", "SCL", "DB"
    public string[] Path { get; set; }         // z. B. ["Plant", "Sub", "Unit", ...]
    public LibraryInfo Library { get; set; }   // null = keine Instanz eines Bibliothekstyps
    public string ModifiedDate { get; set; }   // UTC ISO-8601, z. B. "2026-10-21T11:18:00.000Z" (Openness PlcBlock.ModifiedDate)
    public BlockFacts Facts { get; set; }      // erweiterte Bausteinattribute und Schreibschutz
  }

  /// <summary>
  /// Erweiterte Bausteinattribute aus Openness (Kopf, Speicher, Know-how- und Schreibschutz).
  /// </summary>
  public class BlockFacts {
    public bool IsKnowHowProtected { get; set; }
    public bool IsConsistent { get; set; }
    public bool AutoNumber { get; set; }
    public string HeaderAuthor { get; set; }
    public string HeaderFamily { get; set; }
    public string HeaderName { get; set; }
    public string HeaderVersion { get; set; }
    public string MemoryLayout { get; set; }
    public long LoadMemoryLength { get; set; }
    public long WorkMemoryLength { get; set; }
    public string WriteProtection { get; set; } // Unavailable, Undefined, Protected, Unprotected
  }

  /// <summary>
  /// Know-how- oder Schreibschutz eines Bausteins setzen oder aufheben.
  /// </summary>
  public class ProtectionRequest {
    public string Kind { get; set; }           // "Write" oder "KnowHow"
    public string Action { get; set; }         // Status, Define, Protect, Unprotect, Change
    public string Password { get; set; }
    public string NewPassword { get; set; }    // nur für Action "Change" (Schreibschutz)
  }

  public class  Data {
    // Eindeutige Hardware-Kennungen
    public string DeviceName { get; set; }     // z. B. "PLC_1" (Ebene 1: Device)
    public string DeviceItemName { get; set; } // z. B. "CPU 1516-3 PN/DP" (Ebene 2: DeviceItem)

    // Software- & Bausteininformationen
    public string PlcName { get; set; }        // z. B. "PLC_1" (PlcSoftware)
    public string BlockName { get; set; }      // z. B. "MotorData"
    public int BlockNumber { get; set; }       // z. B. 10
    public string BlockType { get; set; }      // z. B. "GlobalDB"
    public string ProgrammingLanguage { get; set; } // z. B. "LAD", "SCL", "DB"
    public string[] Path { get; set; }         // z. B. ["Plant", "Sub", "Unit", ...]
    public LibraryInfo Library { get; set; }   // null = keine Instanz eines Bibliothekstyps
    public string ModifiedDate { get; set; }   // UTC ISO-8601 (Openness PlcBlock.ModifiedDate)
    public BlockFacts Facts { get; set; }
    public string Format { get; set; }         // "SimaticData/SD" oder "SimaticML/XML"
    public string Content { get; set; }
    public string MultiLingualText { get; set; } 
  }

  /// <summary>
  /// Ergebnis des Exports eines Bausteins in Dateien (GetFile).
  /// </summary>
  public class FileData : Info {
    public string DeviceName { get; set; }
    public string DeviceItemName { get; set; }
    public string PlcName { get; set; }
    public string Format { get; set; }         // "SimaticData/SD" oder "SimaticML/XML"
    public string Directory { get; set; }      // absolutes Dateisystem-Verzeichnis der Dateien
    public string[] Files { get; set; }        // vollständige Pfade der exportierten Dateien
  }

  /// <summary>
  /// Request-Body für das Anlegen oder Überschreiben eines Bausteins (PUT).
  /// </summary>
  public class PutRequest {
    public string[] Path { get; set; }         // Zielordner; null = bisheriger Ordner bzw. Wurzelordner
    public string Format { get; set; }         // "SimaticData/SD" oder "SimaticML/XML"; leer = aus Content ableiten
    public string Content { get; set; }        // .s7dcl- oder SimaticML-Inhalt
    public string MultiLingualText { get; set; } // optionaler .s7res-Inhalt (nur SD)
    public int? BlockNumber { get; set; }      // gewünschte Nummer; null = bisherige Nummer bzw. automatisch
    public string LibraryMode { get; set; }    // nur für Instanzen von Bibliothekstypen: "InTest" oder "Release"; leer = ablehnen
    public string LibraryVersion { get; set; } // Versionsnummer für "Release", z. B. "0.1.37"; leer = Nummer der In-Test-Version
    public string LibraryAuthor { get; set; }  // Autor für "Release"; leer = Autor der bisherigen Version
    public string LibraryComment { get; set; } // Kommentar für "Release"
  }

  /// <summary>
  /// Ergebnis des Anlegens oder Überschreibens eines Bausteins (PUT).
  /// </summary>
  public class PutResult : Info {
    public string DeviceName { get; set; }
    public string DeviceItemName { get; set; }
    public string PlcName { get; set; }
    public bool Created { get; set; }          // true = neu angelegt, false = überschrieben
    public string Format { get; set; }
    public string[] Messages { get; set; }     // Meldungen des TIA-Imports
  }

  /// <summary>
  /// Request-Body für den Export eines Bausteins in Dateien (GetFile, HTTP POST).
  /// Alle Parameter liegen im Body; die URL enthält nur den Routenpfad.
  /// </summary>
  public class GetFileRequest : PlcTargetBody {
    public string Directory { get; set; }      // absolutes Dateisystem-Verzeichnis; Dateien werden direkt dort geschrieben
    public string BlockName { get; set; }
    public string[] Path { get; set; }         // TIA-Ordner; null = ganzer PLC
  }

  /// <summary>
  /// Request-Body für das Anlegen oder Überschreiben eines Bausteins aus Dateien (PUT).
  /// Directory ist das absolute Dateisystem-Verzeichnis mit den Dateien; Path ist der TIA-Zielordner.
  /// </summary>
  public class PutFileRequest {
    public string Directory { get; set; }      // absolutes Dateisystem-Verzeichnis auf dem TIA/REST-Rechner
    public string[] Path { get; set; }         // TIA-Zielordner; null = bisheriger Ordner bzw. Wurzelordner
    public string Format { get; set; }         // "SimaticData/SD" oder "SimaticML/XML"; leer = aus den vorhandenen Dateien ableiten
    public int? BlockNumber { get; set; }      // gewünschte Nummer; null = bisherige Nummer bzw. automatisch
    public string LibraryMode { get; set; }    // nur für Instanzen von Bibliothekstypen: "InTest" oder "Release"; leer = ablehnen
    public string LibraryVersion { get; set; } // Versionsnummer für "Release", z. B. "0.1.37"; leer = Nummer der In-Test-Version
    public string LibraryAuthor { get; set; }  // Autor für "Release"; leer = Autor der bisherigen Version
    public string LibraryComment { get; set; } // Kommentar für "Release"
  }

  /// <summary>
  /// Ein Baustein eines Imports aus mehreren Dateien (PutFileList); Felder wie bei PutFile.
  /// </summary>
  public class PutFileListItem {
    public string Directory { get; set; }      // absolutes Dateisystem-Verzeichnis der Dateien dieses Elements
    public string BlockName { get; set; }
    public string[] Path { get; set; }         // TIA-Ordner; null = bisheriger Ordner bzw. Wurzelordner
    public string Format { get; set; }         // leer = aus den vorhandenen Dateien ableiten
    public int? BlockNumber { get; set; }      // null = bisherige Nummer bzw. automatisch
  }

  /// <summary>
  /// Request-Body für den Import mehrerer Bausteine aus Dateien (PutFileList).
  /// Die Bibliotheksoptionen gelten für alle Instanzen von Bibliothekstypen in der Liste.
  /// </summary>
  public class PutFileListRequest {
    public List<PutFileListItem> Items { get; set; }
    public string LibraryMode { get; set; }
    public string LibraryVersion { get; set; }
    public string LibraryAuthor { get; set; }
    public string LibraryComment { get; set; }
  }

  /// <summary>
  /// Ergebnis des Verwerfens der In-Test-Version eines Bibliothekstyps.
  /// </summary>
  public class DiscardTypeVersionResult : Info {
    public string DeviceName { get; set; }
    public string DeviceItemName { get; set; }
    public string PlcName { get; set; }
    public string DiscardedVersion { get; set; } // verworfene In-Test-Version
  }

  /// <summary>
  /// Ergebnis des Anlegens oder Überschreibens eines Bausteins aus Dateien (PUT).
  /// </summary>
  public class PutFileResult : PutResult {
    public string Directory { get; set; }      // absolutes Dateisystem-Verzeichnis der Dateien
    public string[] Files { get; set; }        // vollständige Pfade der importierten Dateien
  }

  /// <summary>
  /// Neuer Startwert für eine Variable eines Datenbausteins.
  /// </summary>
  public class StartValueUpdate {
    public string Member { get; set; }         // z. B. "Motor.Speed" oder "Values[3]"
    public string Value { get; set; }          // z. B. "100", "TRUE", "16#FF"
  }

  /// <summary>
  /// Request-Body für das Anpassen von Startwerten (PATCH).
  /// </summary>
  public class PatchRequest {
    public List<StartValueUpdate> StartValues { get; set; }
  }

  /// <summary>
  /// Ergebnis einer einzelnen Startwert-Änderung.
  /// </summary>
  public class StartValueChange {
    public string Member { get; set; }
    public string OldValue { get; set; }
    public string NewValue { get; set; }
    public string Error { get; set; }          // null bei Erfolg
  }

  /// <summary>
  /// Ergebnis des Anpassens von Startwerten (PATCH).
  /// </summary>
  public class PatchResult {
    public string DeviceName { get; set; }
    public string DeviceItemName { get; set; }
    public string PlcName { get; set; }
    public string BlockName { get; set; }
    public int BlockNumber { get; set; }
    public string BlockType { get; set; }
    public List<StartValueChange> Changes { get; set; }
  }

  /// <summary>
  /// Ergebnis der Export-Probe für eine ProgrammingLanguage (ein Beispielbaustein).
  /// </summary>
  public class ExportCapabilityInfo {
    public string ProgrammingLanguage { get; set; }
    public string SampleBlockName { get; set; }
    public string SampleBlockType { get; set; }
    public string DeviceName { get; set; }
    public string DeviceItemName { get; set; }
    public string PlcName { get; set; }

    public bool DocumentsSupported { get; set; }
    public string[] DocumentsExtensions { get; set; }
    public string DocumentsError { get; set; }

    public bool XmlSupported { get; set; }
    public string XmlExtension { get; set; }
    public string XmlError { get; set; }
  }
}

