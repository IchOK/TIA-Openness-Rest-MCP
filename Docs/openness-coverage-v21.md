# Openness Coverage — TIA Portal V21 (Domains B & C)

Status against Siemens Openness V21 as exposed by PlcAutomation Tools **1.4.0** (REST + MCP).  
Legend: **vorhanden** | **teilweise** | **fehlt** | **V21-neu** (gate `MinTiaVersion ≥ 21`).

Default ports: MCP **6280**, REST V20 **6281**, REST V21 **6282**. Route capabilities: `GET /api/capabilities` (or `/help`).

---

## B — PLC + Hardware / Online

| Thema | Status | REST / MCP | Notes |
| --- | --- | --- | --- |
| PLC Blocks (list/get/put/file/dir/patch) | vorhanden | `/api/plc/blocks/*`, `tia_plc_blocks_*` | Strong coverage |
| PLC UDTs | vorhanden | `/api/plc/udts/*` | Strong coverage |
| PLC Tags | vorhanden | `/api/plc/tags/*` | Strong coverage |
| Compile | vorhanden | `/api/plc/compile/*` | |
| Cross-references | vorhanden | `/api/plc/xrefs/*` | |
| Devices list | vorhanden | `/api/plc/devices/list` | Device inventory |
| Hardware connections | vorhanden | `/api/plc/hardware/connections/list`, `tia_plc_hardware_connections_list` | Reflection over NetworkInterface / Nodes; Min **20** |
| Hardware parameters | vorhanden | `/api/plc/hardware/parameters/*`, `tia_plc_hardware_parameters_*`, auch `/api/attributes/*` | Katalog mit Access/Typen für Gerät, Baugruppe, Node und Subnetz. Min **20**. Dieselbe List/Get/Put-Form gilt für block, tag, udt, hmi-screen, hmi-screen-item, hmi-tag. |
| Module CRUD | vorhanden | `/api/plc/hardware/modules/*`, `tia_plc_hardware_modules_*` | Liste, Steckplätze, PlugNew, Verschieben, Kopieren, Löschen, ChangeType |
| Online connect / disconnect / status | vorhanden (V21-neu) | `/api/plc/online/*`, `tia_plc_online_*` | Min **21** → 501 on V20 |
| Online Fast Compare | vorhanden | `/api/plc/online/compare`, `tia_plc_online_compare` | `PlcSoftware.CompareToOnline`; `differencesOnly` default true |
| DB online snapshots | vorhanden (V21-neu) | `/api/plc/online/snapshot`, `tia_plc_online_snapshot` | Min **21** |
| Safety Validation | fehlt | — | Out of scope unless API clearly exposed |
| Block WriteProtect / extended attributes | vorhanden | `/api/plc/blocks/protection`, `Facts` on list/get | Know-how plus write protection (provider from V21); header, consistency, memory |
| Tag member settings | vorhanden | tag get/put/patch | ExternalAccessible, ExternalVisible, ExternalWritable; IsSafety is read-only |

---

## C — HMI + Libraries

| Thema | Status | REST / MCP | Notes |
| --- | --- | --- | --- |
| HMI Tags / Alarms / Alarm classes / Logs | vorhanden | `/api/hmi/*`, `tia_hmi_*` | |
| HMI Screens / Screen items | vorhanden | list, copy, `/api/hmi/screens/export` | Layout export includes scalar attributes and nested items |
| Project Graphics | vorhanden (V21-neu) | graphics routes / GraphicsProvider | Min **21**; V20 uses legacy `project.Graphics` where available |
| Text Lists (YML list/export/import) | vorhanden (V21-neu) | `/api/hmi/textlists/*`, `tia_hmi_textlists_*` | Min **21** |
| Graphic Lists (YML list/export/import) | vorhanden (V21-neu) | `/api/hmi/graphiclists/*`, `tia_hmi_graphiclists_*` | Min **21** |
| Project library types list | vorhanden | `/api/library/types/list`, `tia_library_types_list` | Min **20** |
| Update library instances | vorhanden | `/api/library/types/update-instances`, `tia_library_update_instances` | Reflection; may 501/error if API absent |
| Global library sync / instantiate / master copies | vorhanden | `/api/library/global/*`, `/api/library/mastercopies/*`, `/api/library/instantiate`, update-check, update-project, compare | Project library and global library file |
| Screen / layout full export | vorhanden | `/api/hmi/screens/export`, `tia_hmi_screens_export` | JSON layout; optional directory writes one file per screen |

---

## Multi-version / multi-instance (1.4.0)

| Capability | Status |
| --- | --- |
| Dual REST binaries (`runtimes/v20`, `runtimes/v21`) | vorhanden |
| MCP `RestInstances` + `tiaVersion` routing | vorhanden |
| Aggregated `tia_projects_list` with `TiaVersion` | vorhanden |
| Parallel Portal instances (`forceNewInstance`, auto-start if no idle) | vorhanden |
| Background start (`WithoutUserInterface`) | vorhanden (`background=true`, `tia_projects_start_portal`) |

---

## Sources

- Siemens Openness V21 handbook / What’s new
- `PlcAutomation_Tool_Consts/Consts.cs`, `OpennessFeatures.cs`
- MCP tools under `PlcAutomation_Tool_TiaMCP/Tools_*.cs`
