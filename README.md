# VMS_WebGL

Unity WebGL 3D viewer for the VMS host application. It displays the DPAL equipment model in the browser, lets you orbit around it, and overlays live MQTT-style tags as pins and chips. A React (or other web) host can send tag JSON into Unity and receive selection / load events back.

| | |
| --- | --- |
| **Product** | VMS_WebGL |
| **Company** | VMS |
| **Version** | 0.1.0 |
| **Unity** | **6.5 (`6000.5.5f1`)** |

---

## Requirements

Install this exact Unity version before opening the project:

- **Unity Editor:** Unity 6.5 — `6000.5.5f1` (revision `d16e074b49fd`)
- **Modules:** WebGL Build Support
- **Render pipeline:** Universal Render Pipeline (URP) 17.5.0
- **Input:** Unity Input System 1.19.0
- **UI:** uGUI 2.5.0 + TextMesh Pro
- **Target:** WebGL (PWA template)
- **Color space:** Linear

Download: https://unity.com/releases/editor/whats-new/6000.5.5f1

Use **exactly** `6000.5.5f1`. Opening the project in another editor version will change `ProjectSettings/ProjectVersion.txt` and URP assets.

---

## What this project does

- Loads the DPAL 3D model on an off-white studio ground
- Orbit / pan / zoom camera, with a **Reset** view button
- Live tag pins on the mesh, with leader-line chips
- Alarm highlighting when `alarm` is `"true"`
- Drag a pin onto the model to reposition it; positions are saved
- JSON tag feed from a web host
- Mock tag data in the Unity Editor if the host has not sent data yet
- Bidirectional Unity ↔ React bridge for WebGL embeds

---

## Project structure

Startup scene: `Assets/Project Data/Scenes/VMS_WebGL.unity`

---

## Getting started

1. Install **Unity 6.5 (`6000.5.5f1`)** with the **WebGL Build Support** module.
2. Clone this repository.
3. In Unity Hub, add this folder and open it with `6000.5.5f1`.
4. Wait for packages to restore and the first import to finish.
5. Open `Assets/Project Data/Scenes/VMS_WebGL.unity` and press **Play**.

On Play, `DataManager` injects mock tags if the host has not sent JSON yet:

- Suction Pressure (`AI_01`)
- Discharge Pressure (`AI_02`)
- Motor Temperature (`AI_03`)
- Pump Run Status (`DI_04`)
- Vibration RMS (`AI_05`)
- Oil Level (`AI_06`)

---

## Viewer controls

| Action | Input |
| --- | --- |
| Orbit | Left-drag empty space |
| Pan | Right-drag |
| Zoom | Mouse wheel |
| Inspect a tag | Click a pin or chip |
| Reposition a tag | Drag a pin onto the model |
| Reset camera | **Reset** button (bottom-right) |

---

## Host integration (React / web)

Embed the WebGL player in a host page (for example with `react-unity-webgl`). Call Unity with `SendMessage`:

| GameObject | Method | Argument |
| --- | --- | --- |
| `DataManager` | `DataReceiver` | JSON array of tags (string) |
| `AppHandler` | `LoadModel` | Model UID. Empty uses `VMS/DPAL/MODULE01` |

### Tag JSON format

```json
[
  {
    "tag_name": "Suction Pressure",
    "mqtt_tag_name": "AI_01",
    "tag_value": 4.27,
    "alarm": "false"
  }
]
