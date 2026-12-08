# konstruct

**Lift Trainer**: a mixed-reality trainer for safe lifting on the Meta Quest 3.

The trainee wears a Quest 3 connected to a Windows laptop over Quest Link. Room cameras (a Kinect v2 and phones) and
the headset track the trainee's body and the box they lift. The trainer shows the correct way next to the trainee's
own try, scores each joint's posture, speaks its feedback, and lets a teacher record new lessons.

![The virtual hall: the correct way beside the trainee's try, with the posture of the joints that matter most](docs/images/virtual-hall.jpg)

## What it does

- **Laptop setup menu.** Everything is set up on the laptop before the headset goes on: Status, Room, Cameras,
  Calibrate, Real objects, Trainee and task, Place object, Refine and Start VR.
- **One-look calibration.** The headset looks at a printed floor board once; the board places the headset and every
  room camera in the same space.
- **Body tracking that follows the wearer.** A skeleton service on a GPU computer fuses the Kinect, the phones and the
  headset, and follows only the person wearing the headset.
- **Real boxes.** Boxes with printed markers are tracked live and appear in the training.
- **Two places to train.** The virtual hall (VR) or the real room through the headset (passthrough).
- **Teach and Learn.** A teacher records a lifting task step by step; trainees then try each step and see how close
  they came, joint by joint.
- **Voice.** Spoken feedback (Kokoro) and voice commands.
- **Refine.** Recorded teaching steps can be refined offline into a cleaner reference motion.

| Status page | Room page |
|---|---|
| ![Status page of the laptop menu](docs/images/menu-status.png) | ![Room page of the laptop menu](docs/images/menu-room.png) |

![Live avatar views of the fused body, from the Kinect, the cameras and the headset](docs/images/kinescope-views.png)

## Architecture

```mermaid
flowchart LR
    subgraph Laptop
        U["Unity trainer<br/>ITE_Quest"]
        CAM["kamera<br/>camera service :8444<br/>phone page :8443"]
        KIN["kinekt<br/>Kinect bridge :18500"]
        HR["korpus<br/>headset reader :8453"]
        OBJ["karton<br/>object markers :8480"]
        VIEW["kinescope<br/>live views :8470"]
        RIG["koffer<br/>start kit + status :8490"]
        KOM["kompass<br/>board link tools"]
    end
    subgraph GPU computer
        SK["korpus<br/>skeleton service :8452"]
        TTS["kantor<br/>Kokoro speech :8880"]
        REF["kurate<br/>Refine service :8495"]
    end
    Q["Meta Quest 3"] -- Quest Link --> U
    P["Phones"] -- HTTPS --> CAM
    K["Kinect v2"] --> KIN
    U --> CAM & KIN & HR & OBJ & KOM
    CAM & KIN & HR & OBJ -- SSH tunnel --> SK
    U -- ":8452 tunnel" --> SK
    U -- ":8456 tunnel" --> TTS
    U -- ":8495 tunnel" --> REF
    VIEW --> CAM & SK
    RIG --> SK & TTS & REF
```

The services are separate repositories, included here as git submodules under `Quest3/03_Tools`:

| Submodule | Folder | What it is | Port(s) | Runs on |
|---|---|---|---|---|
| [kamera](https://github.com/kamyar94/kamera) | `PoseCams` | Camera service for the Kinect colour camera and phones, and the phone page | 8443, 8444 | laptop |
| [kinekt](https://github.com/kamyar94/kinekt) | `KinectLive` | Kinect v2 bridge and its live page | 18500 | laptop |
| [korpus](https://github.com/kamyar94/korpus) | `InstantHMR_Test` | Skeleton service and headset reader | 8452, 8453 | GPU computer, laptop |
| [kinescope](https://github.com/kamyar94/kinescope) | `Kinesync` | Live views of the feeds, skeletons and avatars | 8470 | laptop |
| [karton](https://github.com/kamyar94/karton) | `ObjectMarkers` | Object (box) marker service | 8480 | laptop |
| [kompass](https://github.com/kamyar94/kompass) | `HeadsetCamera` | Links the headset to the floor board | - | laptop |
| [kantor](https://github.com/kamyar94/kantor) | `KokoroTTS` | Starts and stops the Kokoro speech container | 8456 (tunnel) | GPU computer |
| [koffer](https://github.com/kamyar94/koffer) | `PortableRig` | One-click start and stop of every service, and the status page | 8490 | laptop |
| [kurate](https://github.com/kamyar94/kurate) | `PostProcess` | Refine service for recorded teaching steps | 8495 (tunnel) | GPU computer |

Each submodule's README explains its own setup, options and tests.

## Requirements

- **Laptop:** Windows 10 or 11, Unity **6000.3.23f1**, Git with **Git LFS**, Python 3.11 (and the Python environments
  described in the service READMEs), OpenSSH client.
- **Headset:** Meta Quest 3 in developer mode, with the Meta Horizon Link app on the laptop (Quest Link over USB).
- **Room cameras:** a Kinect v2 with the Kinect for Windows SDK 2.0, and one or more phones with a browser on the
  same network as the laptop.
- **GPU computer:** a Windows computer with an NVIDIA GPU, reachable from the laptop over SSH with key login, with
  Docker Desktop for the speech service. It runs the skeleton service, speech and Refine.
- **Printed boards and markers:** the floor board and box markers printed by the camera and object marker services.

## Setup

1. Clone with the submodules and the large files:

   ```
   git lfs install
   git clone --recurse-submodules https://github.com/kamyar94/konstruct.git
   ```

2. Open `02_Unity/XR_GroupProject_Quest3` in Unity Hub with Unity 6000.3.23f1. The Meta XR Core SDK and MR Utility Kit
   load from `LocalPackages`; the other packages come from Unity's registry.
3. Set up the services' Python environments as their READMEs describe, then point the trainer at them in
   `Quest3/05_Data/Settings`:
   - `tracking.json`: each service's program, arguments, working folder and health check;
   - `pose_cams.json`, `object_markers.json`: the camera and object services' Python and script;
   - `speech.json`: the speech service's address and voice;
   - `body_source.json`, `main_menu.json`, `stand_spot.json`: tracking and menu settings.
4. Prepare the GPU computer (see koffer's README, `Prepare GPU host.cmd`) and tell the scripts where it is:

   ```
   set GPU_HOST=me@<gpu-computer-address>
   ```

   Copy `Quest3/03_Tools/PortableRig/rig.example.json` to `rig.json` and fill in the GPU computers.
5. Print the floor board and lay it on the floor where the cameras can see it.

## Run

1. Start the services: `Quest3/03_Tools/PortableRig/Start presentation.cmd` starts them all and opens the status page
   at `http://127.0.0.1:8490`. Each service can also be started on its own (see its README), or from the Services
   tab of the laptop menu's Status page, which lists the services in `tracking.json`.
2. Connect the Quest 3 over Quest Link.
3. In Unity, open `Assets/GroupProject/Quest3/Scenes/ITE_Quest.unity` and press Play.
4. Work through the laptop menu from Status to Start VR: check the room and cameras, calibrate by looking at the
   board, register and place the box, choose the trainee and task, then put on the headset.

The scene is built by code: **ITE > Build ITE_Quest (Quest 3)** rebuilds it from the scene builder in
`Assets/GroupProject/Editor`.

## Tests

- **Unity:** Window > General > Test Runner > EditMode, or in batch mode:

  ```
  Unity.exe -batchmode -projectPath 02_Unity/XR_GroupProject_Quest3 -runTests -testPlatform EditMode -testResults results.xml
  ```

- **Services:** each submodule's README gives its test command.

## Folder layout

```
konstruct/
├── 02_Unity/XR_GroupProject_Quest3/   Unity project
│   ├── Assets/GroupProject/           the trainer
│   │   ├── Runtime/                   menu, tracking, training, objects, speech, views
│   │   ├── Quest3/                    Quest 3 rig, hands, headset camera, room link, scene
│   │   ├── Editor/                    scene builder and editor tools
│   │   └── Tests/                     EditMode and PlayMode tests
│   ├── Assets/ThirdParty/             third-party models and textures
│   ├── LocalPackages/                 Meta XR packages (Git LFS)
│   ├── Packages/
│   └── ProjectSettings/
├── Quest3/
│   ├── 03_Tools/                      the services (git submodules)
│   ├── 02_Unity/                      marks the folder the trainer looks for
│   └── 05_Data/                       settings and sample object data read by the trainer and the services
├── docs/images/
├── LICENSE.md
└── README.md
```

The trainer finds its data and services relative to the Unity project (`<root>/Quest3/05_Data` and
`<root>/Quest3/03_Tools`), so keep this layout. `Quest3/05_Data` ships the settings (`Settings`) and sample object
data (`Objects`: the registered boxes, their marker sheets and the replay stand-in's camera placement). Profiles,
sessions, recordings, lessons and calibration are written there at run time and stay out of the repository.

## Third-party

These keep their own licences:

| Component | Where | Licence |
|---|---|---|
| Unity packages (URP, XR Interaction Toolkit, XR Hands, OpenXR, AR Foundation and others) | Unity Package Manager | Unity Companion License and their own terms |
| Meta XR Core SDK and MR Utility Kit 209.0.0 | `LocalPackages` | Meta Platform Technologies SDK License |
| Kinect for Windows Unity add-in | `Assets/ThirdParty/Kinect` | Kinect for Windows SDK 2.0 licence |
| Unity VR template content, XR Interaction Toolkit and XR Hands samples, TextMesh Pro | `Assets/VRTemplateAssets`, `Assets/Samples`, `Assets/TextMesh Pro` | Unity Companion License |
| Inter typeface | `Assets/GroupProject/Fonts`, `Assets/GroupProject/Resources/UI` | SIL Open Font License 1.1 |
| Concrete textures | `Assets/ThirdParty/PolyHaven` | CC0 (Poly Haven) |
| Construction worker character | `Assets/ThirdParty/SafeJoints/Worker` | Mixamo terms (Adobe) |
| Warehouse props | `Assets/ThirdParty/XFactory` | terms of the original asset pack |
| Unfinished building scans | `Assets/ThirdParty/UnfinishedBuilding`, `Assets/Environment/Unfinished Building` | terms of the original asset pack |

## Not in this repository

- Trainee profiles, sessions, recordings, lessons, calibration results and camera pictures.
- Model weights and licensed models: InstantHMR, the RTMPose and YOLOX models, RGB MoCap, MAMMA, SMPL-X and the
  Kokoro voices. Each service's README says what it needs and where it looks for it.
- Keys, certificates, `known_hosts` and the machine-specific `rig.json`.
- Built programs (the Kinect bridge is built from source by `build.cmd`).

## Licence

All rights reserved. See [LICENSE.md](LICENSE.md).
