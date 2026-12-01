# Openness Coverage — V20 Gaps (Domain A)

Decisions **2026-11-22** (`1a 2c 3b 4b 5b 6a`) and probe follow-up.

Live: `GET /api/capabilities` (`Features`, `WinCCUnified`, `OnlineApiProbe`).

---

## Decisions (final)

| # | Feature | Decision | Result |
| --- | --- | --- | --- |
| 1a | Project Graphics | So lassen | V20=`project.Graphics`, V21=`GraphicsProvider` |
| 2c | Online Connect/Status/Disconnect | Probe → **nachrüsten** | Gate **Min 20** (Typen `OnlineProvider` u. a. unter V20 PublicAPI gefunden) |
| 3b | Online Snapshot | **not supported** auf V20 | Gate **Min 21** |
| 4b | HMI Text Lists | **V21-only** | Gate **Min 21** |
| 5b | HMI Graphic Lists | **V21-only** | Gate **Min 21** |
| 6a | Hardware Parameters | **V20 und V21** | Gate **Min 20**. Katalog über `GetAttributeInfos` (Gerät, Baugruppe, Node, Subnetz). Revision nach DLL-Vergleich: `Node.SetAttribute` ist in beiden PublicAPI-Assemblies vorhanden. |

---

## Probe notes (this host)

| API | Online-related types | Unified Openness |
| --- | --- | --- |
| V20 `Portal V20\PublicAPI\V20` | 18 (inkl. `Siemens.Engineering.Online.OnlineProvider`) | Typen in `Siemens.Engineering.dll` (`HmiUnified.HmiSoftware`, ~800 Typen). `Siemens.Engineering.Hmi.dll` ist nur eine 20-KB-Hilfsassembly ohne Unified. |
| V21 `Portal V21\PublicAPI\V21\net48` | 20 (inkl. OnlineProvider + Security certs) | Eigene `Siemens.Engineering.WinCCUnified.dll` (Namespace `Siemens.Engineering.HmiUnified`). Klassische HMI-API: `Siemens.Engineering.WinCC.dll`. |

Es gibt auf diesem Host keine Datei `Siemens.Engineering.HmiUnified.dll`. Der REST-Dienst erkennt Unified über `WinCCUnified.dll` (V21) bzw. den Typ `Siemens.Engineering.HmiUnified.HmiSoftware` in `Siemens.Engineering.dll` (V20). Fehlt der Typ, antworten Unified-HMI-Routen mit HTTP **501**.

---

## Still V21-only on V20 REST

- `OnlineSnapshot`
- `HmiTextLists` / `HmiGraphicLists`
- `GraphicsProvider` (Legacy-Pfad auf V20 bleibt)

---

## Available on V20

- Core PLC/HMI (ohne Text/Graphic Lists); Unified-Typen liegen in `Siemens.Engineering.dll`
- `HardwareConnections`, `HardwareParameters`, `Libraries`
- `OnlineAccess` (status/connect/disconnect) — freigeschaltet nach Probe
