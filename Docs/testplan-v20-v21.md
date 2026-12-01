# Testplan MCP — TIA V20 / V21 / Sim

Stand: 2026-12-01 (Nacharbeit FAIL-Ursachen). Während eines Laufs nicht ändern. **Ein Agent**, ein Call nach dem anderen, kein Parallel, keine Subagents, kein Skript, kein PowerShell. Fehler nur loggen, Lauf weiter. Chat nach jedem Call: `REST|SIM|V20|V21 : Test x von n Done|Failed — <tool>, <kurz>`. Bericht: `Docs/testberichte/testbericht-yyyyMMdd-HHmmss.md` (Datum = Kalendertag des Laufs, nicht 2025). Nicht neu bauen.

**Weg:** Spalte **Weg** je Zeile: `TiaPortal`, `PlcSimAdvanced` oder `Shell` (siehe **Einschränkungen**). REST-Ports V20 `6281`, V21 `6282`. API-Key-Header: `X-API-Key: TiaOpennessDefaultToken`.

## Einschränkungen (Agents)

- **Standard:** Jede Testzeile = genau **ein** MCP-Werkzeugaufruf (`TiaPortal` / `PlcSimAdvanced`), kein Parallel, kein Skript.
- **Shell:** Nur wo **Weg** = `Shell` steht (REST-Block, `dir`-Vorbereitung, SIM-Wartezeile nach Manager-Restart). Sonst **keine** Terminal-Befehle.
- **Lokal lesen (HTTP auf diesem Rechner):** Tools wie **WebFetch** erreichen `localhost` / `127.0.0.1` nicht — für REST-Zeilen daher **Shell** mit **`curl.exe`**, Ausgabe (Status, Header, Body) dort auswerten. **Kein** Browser-MCP statt `curl.exe` für REST.
- **Windows:** Ein **Einzeiler** `curl.exe` pro Test; **kein PowerShell** (`Invoke-WebRequest`, `Invoke-RestMethod`, `.ps1`).
- **Bericht:** Datei unter `Docs/testberichte/` mit dem **Datei-Editor** schreiben, kein Shell-Skript.

`curl.exe`-Muster (Platzhalter ersetzen): ohne Key nur URL; mit Key zusätzlich `-H "X-API-Key: TiaOpennessDefaultToken"`. Status und Header sichtbar: `curl.exe -sS -D - -o - "<URL>"` ([-H …]).

## Konstanten

| | |
|---|---|
| Leseprojekt | V20 `C:\DATA\Projekt\_TEMP\TopCtrl_V3_Eng\TopCtrl_V3_Eng.ap20` · V21 `…\TopCtrl_V3_Eng_V21\TopCtrl_V3_Eng_V21.ap21` |
| Kopie | V20 `C:\DATA\Projekt\_TEMP\TopCtrl_V3_Eng_Copy\TopCtrl_V3_Eng_Copy.ap20` · V21 `…\TopCtrl_V3_Eng_V21_Copy\TopCtrl_V3_Eng_V21_Copy.ap21` |
| Bibliothek | V20 `C:\DATA\OldLibs\TopCtrl_V3_Beta2_V20\TopCtrl_V3_Beta_V20.al20` · V21 `…\TopCtrl_V3_Beta2_V21\TopCtrl_V3_Beta2_V21.al21` |
| Station / PN / HMI / Bild / Baustein / UDT / Tabelle | `S71500/ET200MP-Station_3` · `PROFINET-Schnittstelle_1` `X1` · `UNI_Test700` · `Prozess/1000 Hauptbild` · `aCall` · `tbRawData_Hmi_T` · `Standard-Variablentabelle` |
| CPU lesen / Kopie | `PLC_LIB` · `PLC_LIB_V20_Copy` / `PLC_LIB_V21_Copy` |
| Sim-IP | V20 `192.168.1.20` · V21 `192.168.1.21` · Maske `255.255.255.0` · Segment `192.168.1.0/24` |
| Adapter `pcIf` | **Nur** aus **SIM-01a** `plcsim_adapters_list` `ipv4Subnet`=Sim-Segment. `plcsim_instances_list` / `NetInterfaces` nicht für die Zuweisung. Genau ein `InSubnet[]` mit `Assignment`: `pcIf`=`Assignment.NetInterfaceName`, `pcIfIndex`=`Assignment.NetInterfaceIndex`, `pcInterfaceName`=`Assignment.PcInterfaceName`. 0 oder >1 in `InSubnet`, kein `Assignment`, oder SIM-01a Failed → `pcIf`/`pcIfIndex`/`pcInterfaceName` leer; SIM-05, SIM-07, ON-07 = Failed |
| `dir` | leeres Verzeichnis, absolut; vor erster TIA-Phase per **Shell** (0.1) anlegen/leeren |
| `processId`/`projectName` | nur aus dem **letzten erfolgreichen** `tia_projects_open` **dieser** Phase. Nach Portal-Neustart oder HTTP **404 Process** einmal `tia_projects_list` (zählt nicht als extra Test-ID), neue Ids verwenden; 404 Process danach nicht als Software-FAIL werten |

Portal nur mit `tia_projects_close quit=true` beenden. Fremde Portale/Instanzen nicht anfassen. V20-Gate `requires Openness V21` auf Gate-Zeile = bestanden.

Ablauf: REST V20 → REST V21 → Sim-MCP (inkl. beide Online-Instanzen) → TIA V20 → TIA V21.

---

## 0 Vorprüfung

| # | Weg | Call | Erwartung |
|---|---|---|---|
| 0.1 | `Shell` | `dir` einmalig anlegen und Inhalt leeren (z. B. leeres Temp-Verzeichnis unter `C:\DATA\…`; kein Skript) | Verzeichnis existiert, keine Dateien darin |
| 0.2 | `TiaPortal` | Werkzeugliste | ohne `plcsim_*` |
| 0.3 | `PlcSimAdvanced` | Werkzeugliste | 9× `plcsim_*` (4 Instanzen, 4 Prozesse, 1 Adapter) |
| 0.4 | `TiaPortal` | `tia_projects_list` `tiaVersion=20` | 200, Array, auch leer |
| 0.5 | `TiaPortal` | `tia_projects_list` `tiaVersion=21` | 200, Array, auch leer |

Vorprüfung fehlgeschlagen → trotzdem weiter.

---

## 1 REST V20 dann 2 REST V21

`n = 7` je Version. Chat `REST : Test x von 14`. **Weg** überall `Shell` (`curl.exe`, siehe **Einschränkungen**).
- Erst V20: `<VERSION_PORT>` = `6281`, Major `20` in der Erwartung
- Dann V21: `<VERSION_PORT>` = `6282`, Major `21`

| # | ID | Weg | Call | Erwartung |
|---|---|---|---|---|
| 1 | REST-01 | `Shell` | `curl.exe -sS -D - -o - "http://localhost:<VERSION_PORT>/api/health"` | HTTP **200**; Body enthält Major `20` bzw. `21` |
| 2 | REST-02 | `Shell` | `curl.exe -sS -D - -o - "http://localhost:<VERSION_PORT>/api/capabilities"` | HTTP **200**. V20: Snapshot/Text/Grafik aus, HW-Parameter an. V21: diese drei an. `PlcSimAdvanced.Enabled=false` |
| 3 | REST-03 | `Shell` | `curl.exe -sS -D - -o - "http://localhost:<VERSION_PORT>/help"` | HTTP **200**; Body enthält `download-simulation` und `library/global/types` |
| 4 | REST-N01 | `Shell` | `curl.exe -sS -D - -o - "http://127.0.0.1:<VERSION_PORT>/api/health"` | HTTP **400**; ungültiger Host |
| 5 | REST-N02 | `Shell` | `curl.exe -sS -D - -o - "http://localhost:<VERSION_PORT>/api/plc/devices/list"` | HTTP **401** |
| 6 | REST-N03 | `Shell` | `curl.exe -sS -D - -o - -H "X-API-Key: TiaOpennessDefaultToken" "http://localhost:<VERSION_PORT>/api/does-not-exist"` | HTTP **404**; Body `Unknown route` |
| 7 | REST-N05 | `Shell` | `curl.exe -sS -D - -o - -H "X-API-Key: TiaOpennessDefaultToken" "http://localhost:<VERSION_PORT>/api/plc/online/download-simulation"` | HTTP **405**; Response-Header `Allow: POST` |

---

## 3 Sim-MCP

`n = 17`. Chat `SIM : Test x von 17`. Kein Portal, kein `tiaVersion`. Adapterzuweisung **nur** über **SIM-01a** (`plcsim_adapters_list`); die Werte gelten bis SIM-08 und für ON-07 beider TIA-Phasen.

| # | ID | Weg | Call | Erwartung |
|---|---|---|---|---|
| 1 | SIM-P01 | `PlcSimAdvanced` | `plcsim_processes_list` | 200. Gruppen `runtimeManager`, `controlPanel`, `instanceWorkers`. Kein Portal, kein REST |
| 2 | SIM-P02 | `PlcSimAdvanced` | `plcsim_processes_start` `kind=runtimeManager` | 200. Manager läuft oder `AlreadyRunning` |
| 3 | SIM-P03 | `PlcSimAdvanced` | `plcsim_processes_start` `kind=controlPanel` | 200. Control Panel sichtbar |
| 4 | SIM-P04 | `PlcSimAdvanced` | `plcsim_processes_stop` `kind=controlPanel` | 200. Panel weg |
| 5 | SIM-P-N01 | `PlcSimAdvanced` | `plcsim_processes_stop` `processId`=TiaMCP oder REST (Portal nur falls offen) | Ablehnung. Prozess lebt |
| 6 | SIM-P-N02 | `PlcSimAdvanced` | `plcsim_processes_start` `kind=instanceWorkers` | Fehler (Worker nur über Manager/PowerOn) |
| 7 | SIM-P05 | `PlcSimAdvanced` | `plcsim_processes_restart` `kind=runtimeManager` | 200. Manager läuft. `McpRestart.Scheduled=true`, `WaitSecondsBeforeNextCall` gesetzt. Antwort kommt noch vom **alten** MCP; der Prozess startet sich danach neu (frische Siemens-API, sonst ConnectionError -10) |
| 8 | SIM-P05w | `Shell` | `cmd /c timeout /t 10 /nobreak >NUL` | Warten, **kein** PlcSim-MCP-Call. Erst danach SIM-01, dann **SIM-01a**. Dauer ≥ `WaitSecondsBeforeNextCall` aus SIM-P05 (Standard 10 s). Exit 0 |
| 9 | SIM-01 | `PlcSimAdvanced` | `plcsim_instances_list` | Nach SIM-P05w, **neuer** MCP-Prozess. 200. `Status.Enabled=true`, `InstalledVersions` enthält `8.0` oder gewählt, `Instances[]`. `NetInterfaces` nur prüfen, **nicht** als `pcIf` merken |
| 10 | SIM-01a | `PlcSimAdvanced` | `plcsim_adapters_list` `ipv4Subnet=192.168.1.0/24` | **Pflicht** vor SIM-05/07 und ON-07. 200. `Adapters[]`: echte NICs, IPv4 nur der eigenen NIC, `Assignment` bei PLCSIM-Match. Genau ein `InSubnet` mit `Assignment` → Konstanten `pcIf` / `pcIfIndex` / `pcInterfaceName` setzen. 0 oder >1 oder ohne `Assignment` = Failed, Konstanten leer |
| 11 | SIM-02 | `PlcSimAdvanced` | `plcsim_instances_create` `name=McpSimAdv` `cpuType=CPU1500_Unspecified` `powerOn=false` | 200. `Created=true` oder bereits vorhanden |
| 12 | SIM-03 | `PlcSimAdvanced` | `plcsim_instances_put` `name=McpSimAdv` `cpuType=CPU1516F` | 200. `CpuType=CPU1516F` |
| 13 | SIM-04 | `PlcSimAdvanced` | `plcsim_instances_delete` `name=McpSimAdv` | 200. `Deleted=true` |
| 14 | SIM-05 | `PlcSimAdvanced` | `plcsim_instances_create` `name=PLC_LIB_V20_Copy` `ipAddress=192.168.1.20` `subnetMask=255.255.255.0` `powerOn=true` `operatingState=Stop` `networkMode=TCPIPSingleAdapter` `netInterfaceName`=`pcIf` `netInterfaceIndex`=`pcIfIndex` (beide aus SIM-01a) | 200. STOP, TCPIP, IP enthält `192.168.1.20`. Schon da mit gleicher IP/STOP/Adapter = bestanden. `pcIf` leer = Failed, Call trotzdem |
| 15 | SIM-07 | `PlcSimAdvanced` | wie 14, `name=PLC_LIB_V21_Copy` `ipAddress=192.168.1.21` | 200. STOP, IP `192.168.1.21`. `pcIf` leer = Failed, Call trotzdem |
| 16 | SIM-06 | `PlcSimAdvanced` | `plcsim_instances_delete` `name=PLC_LIB_V20_Copy` | **nach V20-Schritt 105.** Chat `SIM : Test 16 von 17`. 200 `Deleted=true`. `PLC_LIB_V21_Copy` bleibt |
| 17 | SIM-08 | `PlcSimAdvanced` | `plcsim_instances_delete` `name=PLC_LIB_V21_Copy` | **nach V21-Schritt 105.** Chat `SIM : Test 17 von 17`. 200 `Deleted=true`. Fremde Instanzen bleiben |

---

## 4 TIA je Version

Dieselbe Tabelle zuerst `tiaVersion=20`, dann `21`. Chat `V20|V21 : Test x von 106`. Weg überall `TiaPortal`, außer der Sim-Delete-Zeile nach 105.

Lesen: `deviceItemName=PLC_LIB`, `processId`/`projectName` aus Schritt 2.  
Kopie ab Schritt 49: `deviceItemName=PLC_LIB_V20_Copy` bzw. `PLC_LIB_V21_Copy`, `processId`/`projectName` aus Schritt 49.  
Immer: `deviceName=S71500/ET200MP-Station_3`.

### Lesen

| # | ID | Weg | Call | Erwartung |
|---|---|---|---|---|
| 1 | C-01 | `TiaPortal` | `tia_projects_list` | 200, Array, auch leer |
| 2 | PRJ-open | `TiaPortal` | `tia_projects_open` `path`=Leseprojekt | 200. `processId`, Name. `AlreadyOpen` ok |
| 3 | DEV-01 | `TiaPortal` | `tia_plc_devices_list` | 200, enthält `PLC_LIB` |
| 4 | BLK-01 | `TiaPortal` | `tia_plc_blocks_list` | 200, enthält `aCall` |
| 5 | BLK-02 | `TiaPortal` | `tia_plc_blocks_get` `blockName=aCall` | 200, Format SD oder XML, `Facts` |
| 6 | BLK-03 | `TiaPortal` | `tia_plc_blocks_get_file` `blockName=aCall` `directory=dir` | 200, Datei in `dir` |
| 7 | BLK-04 | `TiaPortal` | `tia_plc_blocks_get_dir` `directory=dir` `path`=Ordner von `aCall` (nicht ganze CPU) | 200, Export. Zeitlimit = Failed |
| 8 | BLK-05 | `TiaPortal` | `tia_plc_blocks_get_file_list` `directory=dir` Namen klein | 200 |
| 9 | BLK-15 | `TiaPortal` | `tia_plc_blocks_list_export_capabilities` | 200, Formate |
| 10 | UDT-01 | `TiaPortal` | `tia_plc_udts_list` | 200, enthält `tbRawData_Hmi_T` |
| 11 | UDT-02 | `TiaPortal` | `tia_plc_udts_get` `typeName=tbRawData_Hmi_T` | 200 |
| 12 | UDT-03 | `TiaPortal` | `tia_plc_udts_get_file` `typeName=tbRawData_Hmi_T` `directory=dir` | 200, Datei |
| 13 | UDT-05 | `TiaPortal` | `tia_plc_udts_get_file_list` `directory=dir` | 200 |
| 14 | TAG-01 | `TiaPortal` | `tia_plc_tagtables_list` | 200, Standardtabelle |
| 15 | TAG-02 | `TiaPortal` | `tia_plc_tagtables_get` `tableName=Standard-Variablentabelle` | 200, `Tag_1`, Safety-Felder |
| 16 | TAG-03 | `TiaPortal` | `tia_plc_tagtables_get_file` `directory=dir` | 200, Datei |
| 17 | TAG-05 | `TiaPortal` | `tia_plc_tagtables_get_file_list` `directory=dir` | 200 |
| 18 | XRF-01 | `TiaPortal` | `tia_plc_xrefs_get` `objectName=aCall` `objectKind=Block` | 200 |
| 19 | HW-01 | `TiaPortal` | `tia_plc_hardware_connections_list` | 200, `X1` mit Adresse |
| 20 | HW-02 | `TiaPortal` | `tia_plc_hardware_modules_list` | 200, `PLC_LIB`, `PROFINET-Schnittstelle_1` |
| 21 | HW-03 | `TiaPortal` | `tia_plc_hardware_modules_slots` `container`=Rack | 200, `PositionNumber` |
| 22 | HW-10 | `TiaPortal` | `tia_plc_hardware_parameters_list` `deviceItemName=PROFINET-Schnittstelle_1` `target=node` `nodeName=X1` `includeValues=true` | 200, `Address` ReadWrite, projektierte IP |
| 23 | HW-11 | `TiaPortal` | `tia_plc_hardware_parameters_get` Knoten `X1` `name=Address` | 200, Wert = HW-10 |
| 24 | ATT-02 | `TiaPortal` | `tia_attributes_list` `objectKind=block` `blockName=aCall` | 200, Attributliste |
| 25 | ATT-03 | `TiaPortal` | `tia_attributes_get` lesbares Attribut aus 24 | 200, `CanRead=true` |
| 26 | HMI-01 | `TiaPortal` | `tia_hmi_devices_list` | 200, `UNI_Test700`. Fehlt `HmiSoftware` → 501, restliche HMI dieser Version 501 |
| 27 | HMI-02 | `TiaPortal` | `tia_hmi_tags_list` | 200, ≥1 Tag |
| 28 | HMI-03 | `TiaPortal` | `tia_hmi_tags_get_file` `directory=dir` | 200, Datei |
| 29 | HMI-07 | `TiaPortal` | `tia_hmi_alarms_list` | 200 |
| 30 | HMI-10 | `TiaPortal` | `tia_hmi_alarmclasses_list` | 200 |
| 31 | HMI-13 | `TiaPortal` | `tia_hmi_logs_list` | 200 |
| 32 | HMI-16 | `TiaPortal` | `tia_hmi_screens_list` | 200, `Prozess/1000 Hauptbild` |
| 33 | HMI-17 | `TiaPortal` | `tia_hmi_screens_export` `screen=Prozess/1000 Hauptbild` | 200, Elemente |
| 34 | HMI-18 | `TiaPortal` | `tia_hmi_screens_items_list` `screen=Prozess/1000 Hauptbild` | 200 |
| 35 | HMI-20/21 | `TiaPortal` | `tia_hmi_textlists_list` | V20: 501 / `requires Openness V21`. V21: 200 |
| 36 | HMI-25/26 | `TiaPortal` | `tia_hmi_graphiclists_list` | V20: 501 / `requires Openness V21`. V21: 200 |
| 37 | PRJ-02 | `TiaPortal` | `tia_project_graphics_list` | 200 (V20 `project.Graphics`, V21 `GraphicsProvider`) |
| 38 | LIB-01 | `TiaPortal` | `tia_library_types_list` | 200, Projektbibliothek |
| 39 | LIB-ver | `TiaPortal` | `tia_library_types_versions` ein Typ aus 38 | 200, Versionen |
| 40 | LIB-04 | `TiaPortal` | `tia_library_mastercopies_list` | 200, Projektbibliothek |
| 41 | LIB-08 | `TiaPortal` | `tia_library_update_check` | 200, darf leer sein |
| 42 | MSG-01 | `TiaPortal` | `tia_topctrl_plc_messages_list` | 200, Liste oder leer |
| 43 | MSG-02 | `TiaPortal` | `tia_topctrl_plc_messages_get_file` `directory=dir` | 200, Datei wenn 42 Einträge hat |
| 44 | ON-01 | `TiaPortal` | `tia_plc_online_status` `deviceItemName=PLC_LIB` | 200, `State` gesetzt, `Offline` ok |
| 45 | LIB-02 | `TiaPortal` | `tia_library_global_list` | 200, Liste darf leer sein |
| 46 | LIB-03 | `TiaPortal` | `tia_library_global_types` `libraryPath`=Bibliothek dieser Version | 200, Typen. Bibliothek danach zu |
| 47 | LIB-10 | `TiaPortal` | `tia_library_compare` `libraryPath`=dieselbe Datei | 200 |
| 48 | PRJ-04 | `TiaPortal` | `tia_projects_close` `quit=true` Leseprojekt | 200, `PortalQuit=true` |

### Kopie

| # | ID | Weg | Call | Erwartung |
|---|---|---|---|---|
| 49 | PRJ-open2 | `TiaPortal` | `tia_projects_open` `path`=Kopie `forceNewInstance=true` | 200, neuer `processId`. Open fehlgeschlagen → folgende Writes Failed, trotzdem aufrufen |
| 50 | PRJ-N03 | `TiaPortal` | `tia_projects_save` `projectName=does-not-exist` echter `processId` | 404 |
| 51 | PRJ-N04 | `TiaPortal` | `tia_projects_close` `projectName=does-not-exist` ohne `quit` | 404, Portal bleibt |
| 52 | PRJ-N05 | `TiaPortal` | `tia_projects_start_portal` `tiaVersion=19` | 400, kein extra Portal |
| 53 | BLK-06 | `TiaPortal` | `tia_plc_blocks_put` GlobalDB `McpTestDb` Bool `xFlag` | 200, danach getbar |
| 54 | BLK-07 | `TiaPortal` | `tia_plc_blocks_put_file` Datei aus Schritt 6 | 200 |
| 55 | BLK-08 | `TiaPortal` | `tia_plc_blocks_put_dir` `directory` aus Schritt 7 | 200 |
| 56 | BLK-09 | `TiaPortal` | `tia_plc_blocks_put_file_list` | 200 |
| 57 | BLK-10 | `TiaPortal` | `tia_plc_blocks_patch` `McpTestDb` Member `xFlag` | 200 |
| 58 | BLK-11 | `TiaPortal` | `tia_plc_blocks_protection` `blockName=aCall` `Kind=Write` `Action=Status` | 200, `Facts` |
| 59 | BLK-14 | `TiaPortal` | `tia_plc_blocks_discard_type_version` Baustein ohne Typversion | fachlicher Fehler, Baustein bleibt |
| 60 | UDT-06 | `TiaPortal` | `tia_plc_udts_put` neuer Typ | 200 |
| 61 | UDT-07 | `TiaPortal` | `tia_plc_udts_put_file` Datei aus Schritt 12 | 200 |
| 62 | UDT-04 | `TiaPortal` | `tia_plc_udts_get_dir` `directory=dir` | 200 |
| 63 | UDT-08 | `TiaPortal` | `tia_plc_udts_put_dir` | 200 |
| 64 | UDT-09 | `TiaPortal` | `tia_plc_udts_put_file_list` | 200 |
| 65 | UDT-10 | `TiaPortal` | `tia_plc_udts_discard_type_version` `tbRawData_Hmi_T` | 409 oder fachlicher Fehler = bestanden |
| 66 | TAG-04 | `TiaPortal` | `tia_plc_tagtables_get_dir` `directory=dir` | 200 |
| 67 | TAG-06 | `TiaPortal` | `tia_plc_tagtables_patch` ein Bool `ExternalWritable` | 200, Wert lesbar |
| 68 | TAG-07 | `TiaPortal` | `tia_plc_tagtables_put` neue Tabelle | 200, GET findet sie |
| 69 | TAG-08 | `TiaPortal` | `tia_plc_tagtables_put_file` | 200 |
| 70 | TAG-09 | `TiaPortal` | `tia_plc_tagtables_put_dir` | 200 |
| 71 | TAG-10 | `TiaPortal` | `tia_plc_tagtables_put_file_list` | 200 |
| 72 | CMP-01 | `TiaPortal` | `tia_plc_compile_item` konsistenter Baustein | 200, Compilergebnis |
| 73 | CMP-02 | `TiaPortal` | `tia_plc_compile_plc` | 200, Laufzeit ins Bericht |
| 74 | HW-04 | `TiaPortal` | `tia_plc_hardware_modules_plug` freier Slot, gültige `typeIdentifier` | 200, Modul im Baum |
| 75 | HW-05 | `TiaPortal` | `tia_plc_hardware_modules_move` Modul aus 74 | 200 |
| 76 | HW-06 | `TiaPortal` | `tia_plc_hardware_modules_copy` Modul aus 74 | 200 |
| 77 | HW-07 | `TiaPortal` | `tia_plc_hardware_modules_change_type` nur wenn Katalog-Alternative | 200 oder fachlich „keine Alternative“ = bestanden |
| 78 | HW-08 | `TiaPortal` | `tia_plc_hardware_modules_delete` Testmodul aus 74 | 200, `Deleted=true` |
| 79 | HW-12 | `TiaPortal` | `tia_plc_hardware_parameters_put` `Comment` der PN-Schnittstelle Testtext | 200, GET = geschrieben |
| 80 | ATT-09 | `TiaPortal` | `tia_attributes_put` `CanWrite`-Attribut von `McpTestDb` | 200, GET gleich |
| 81 | PRJ-03 | `TiaPortal` | `tia_project_graphics_cleanup_duplicates` | 200, Anzahl oder leer |
| 82 | LIB-06 | `TiaPortal` | `tia_library_mastercopies_create` Quelle `aCall` | 200 |
| 83 | LIB-07 | `TiaPortal` | `tia_library_instantiate` Master Copy aus 82, neuer Name | 200 |
| 84 | LIB-09 | `TiaPortal` | `tia_library_update_project` Typ mit Differenz aus 41; ohne Differenz: 200 oder „nichts zu aktualisieren“ | 200, oder 409/`SetAsDefault` mit klarem Text, oder 200 mit `Warnings` zu SetAsDefault (analog HW-07 fachlich ok) |
| 85 | LIB-11 | `TiaPortal` | `tia_library_types_update_instances` Typ mit Instanzen, sonst fachlich leer | 200, oder 409/`SetAsDefault` / `Warnings` wie LIB-09 = bestanden |
| 86 | HMI-04 | `TiaPortal` | `tia_hmi_tags_put` neuer Tag | 200, in Liste |
| 87 | HMI-05 | `TiaPortal` | `tia_hmi_tags_put_file` `directory=dir` — Import sucht `dir\<Copy-Projektname>\<HmiName>\Tags`. Lese-Export (HMI-03) liegt unter dem **Lese**-Projektnamen; fehlt der Copy-Baum, vorher `tia_hmi_tags_get_file` auf der **Kopie** (wie HMI-03, zählt nicht extra) | 200 |
| 88 | HMI-06 | `TiaPortal` | `tia_hmi_tags_delete` Tag aus 86 | 200 |
| 89 | HMI-08 | `TiaPortal` | `tia_hmi_alarms_put` Testmeldung | 200 |
| 90 | HMI-09 | `TiaPortal` | `tia_hmi_alarms_delete` Testmeldung | 200 |
| 91 | HMI-11 | `TiaPortal` | `tia_hmi_alarmclasses_put` Testklasse | 200 |
| 92 | HMI-12 | `TiaPortal` | `tia_hmi_alarmclasses_delete` Testklasse (keine Systemklasse) | 200 |
| 93 | HMI-14 | `TiaPortal` | `tia_hmi_logs_put` Testarchiv | 200 |
| 94 | HMI-15 | `TiaPortal` | `tia_hmi_logs_delete` Testarchiv | 200 |
| 95 | HMI-19 | `TiaPortal` | `tia_hmi_screens_items_copy` Quellbild, Zielelement, BMK | 200 |
| 96 | HMI-22/23 | `TiaPortal` | `tia_hmi_textlists_export` `directory=dir` | V20: 501. V21: 200, YML |
| 97 | HMI-24 | `TiaPortal` | `tia_hmi_textlists_import` `directory` aus 96 | V20: 501. V21: 200 |
| 98 | HMI-27/28 | `TiaPortal` | `tia_hmi_graphiclists_export` `directory=dir` | V20: 501. V21: 200, YML |
| 99 | HMI-29 | `TiaPortal` | `tia_hmi_graphiclists_import` `directory` aus 98 | V20: 501. V21: 200 |
| 100 | MSG-03 | `TiaPortal` | `tia_topctrl_hmi_messages_sync` HMI `UNI_Test700` | 200 |
| 101 | ON-07 | `TiaPortal` | `tia_plc_online_download_simulation` CPU=Kopien-CPU, Instanz gleicher Name, `pcInterfaceName`=`pcInterfaceName` (Konstante aus SIM-01a) `targetInterfaceName=X1` | 200, `ErrorCount=0`. `pcInterfaceName` leer oder Connect-Fehler = Failed |
| 102 | ON-02 | `TiaPortal` | `tia_plc_online_connect` Kopien-CPU | 200, Status nicht `Offline` |
| 103 | ON-04 | `TiaPortal` | `tia_plc_online_compare` `differencesOnly=true` | 200. Wenn 101/102 fehl: Offline-Text = bestanden (ON-N03), leeres 200 = Failed |
| 104 | ON-05/06 | `TiaPortal` | `tia_plc_online_snapshot` `blockName=McpTestDb` | V20: 501 / `requires Openness V21`. V21: 200 oder fachlicher DB/Offline-Text. `no Snapshot method` = Failed |
| 105 | ON-03 | `TiaPortal` | `tia_plc_online_disconnect` | 200, `Offline` |
| — | SIM-06/08 | `PlcSimAdvanced` | Sim-MCP Zeile 16 (V20, SIM-06) bzw. 17 (V21, SIM-08) | Chat `SIM : Test 16 von 17` bzw. `SIM : Test 17 von 17` |
| 106 | PRJ-05 | `TiaPortal` | `tia_projects_close` `discardChanges=true` `quit=true` | 200, `PortalQuit=true` |

Nach 106 V20: V20-Portal weg, V20-Sim-Instanz weg, V21-Sim-Instanz bleibt. Dann Tabelle mit `tiaVersion=21` von vorn.

---

## Bericht (Ende)

Markdown-Datei `Docs/testberichte/testbericht-yyyyMMdd-HHmmss.md` per **Datei-Editor** anlegen (kein Shell).

| Ist | Bedeutung |
|---|---|
| bestanden | Call = Erwartung |
| fehlgeschlagen | Exception, falscher Status, fachlicher Fehler auf Erfolgszeile |

Zähler: REST 14 + SIM 17 + V20 106 + V21 106 (+ optional 0.1 `dir`, nicht im Zähler).

## Relauf nur FAIL-IDs

Kein zweiter Voll-Lauf. Nur Zeilen mit Ist=`fehlgeschlagen` aus dem letzten Bericht. Portal-Kopie `forceNewInstance`; Sim-Instanzen bei Bedarf neu. **SIM-01a immer**, sobald SIM-05, SIM-07 oder ON-07/ON-02 im Relauf stehen (`pcIf` nicht aus einem alten Bericht übernehmen). Reihenfolge: SIM-P05, SIM-P05w, SIM-01, **SIM-01a**, SIM-02…04, SIM-05, SIM-07 → V20-Kopie LIB-09, LIB-11, MSG-03, ON-07 (`pcInterfaceName` aus SIM-01a), ON-02, ON-04, ON-03, SIM-06, PRJ-05 → V21-Kopie CMP-01, LIB-09, HMI-05 (nach Copy-Export), ON-07, ON-02, SIM-08, PRJ-05. Neuer Bericht nur diese IDs plus Verweis auf den Voll-Lauf.
