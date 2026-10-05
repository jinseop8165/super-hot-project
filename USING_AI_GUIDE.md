이 저장소는 3명이 공동 개발하는 Unity 팀프로젝트입니다.

당신은 이 프로젝트에서 파일 생성, 코드 작성, 구조 제안, 리팩터링, Scene/Prefab 구성 등을 수행할 때 아래 프로젝트 구조를 기준으로 작업해야 합니다.

현재 프로젝트의 기본 구조는 다음과 같습니다.

Assets/
├── Scenes/
├── Scripts/
│   ├── Core/
│   ├── Player/
│   ├── Enemy/
│   ├── Stage/
│   └── UI/
├── Prefabs/
│   ├── Player/
│   ├── Enemy/
│   ├── Weapons/
│   ├── Environment/
│   └── UI/
├── Art/
│   ├── Models/
│   ├── Materials/
│   ├── Textures/
│   └── Animations/
├── Audio/
└── ScriptableObjects/

이 구조를 프로젝트의 기준 구조로 간주하세요.

파일을 새로 생성할 때는 기능에 맞는 기존 폴더에 배치하고, 불필요한 최상위 폴더나 별도의 개인용 구조를 새로 만들지 마세요.

예를 들어:

- 플레이어 관련 Script는 `Assets/Scripts/Player/`
- 적 AI 관련 Script는 `Assets/Scripts/Enemy/`
- 공용 시스템은 `Assets/Scripts/Core/`
- 스테이지 관련 Script는 `Assets/Scripts/Stage/`
- UI 관련 Script는 `Assets/Scripts/UI/`
- 플레이어 Prefab은 `Assets/Prefabs/Player/`
- 적 Prefab은 `Assets/Prefabs/Enemy/`
- 무기 Prefab은 `Assets/Prefabs/Weapons/`
- 환경 오브젝트 Prefab은 `Assets/Prefabs/Environment/`

에 배치하세요.

Scene은 게임 오브젝트를 조립하고 배치하는 역할을 중심으로 사용하고, 실제 게임 로직은 가능한 한 Script와 Prefab 내부에 구현하세요.

동일한 기능의 Prefab이나 Script를 Scene별 또는 개발자별로 중복 생성하지 마세요. 공용 기능은 하나의 Prefab 또는 Script를 만들고 여러 Scene에서 재사용하는 구조를 우선하세요.

기존 Scene, Prefab, Script, Material, Texture, Audio 등의 파일 경로나 이름을 임의로 변경하지 마세요. 경로 변경이나 구조 개편이 필요한 경우에는 기존 구조를 바로 수정하지 말고 먼저 변경 대상과 이유를 설명하세요.

Unity의 `.meta` 파일은 Unity Asset 참조를 유지하기 위해 필요한 파일이므로 삭제하거나 무시 대상으로 처리하지 마세요.

README 파일은 별도의 명시적인 요청이 없는 한 수정하지 마세요.

Scene 파일을 단순한 빈 텍스트 파일로 생성하지 마세요. 새로운 `.unity` Scene이 필요하다면 Unity Editor에서 생성하는 것을 전제로 안내하세요.

개인 기능 테스트가 필요한 경우 별도의 개발용 Scene을 사용할 수 있지만, 실제 게임에서 사용하는 공용 Prefab과 Script는 위의 공용 폴더에 유지하세요.

예:

Assets/Scenes/
├── Main.unity
├── Stage01.unity
├── Stage02.unity
└── Dev/
    ├── Dev_Player.unity
    ├── Dev_Enemy.unity
    └── Dev_Stage.unity

`Dev_*` Scene은 기능 테스트와 배치 확인 용도로 사용하고, 실제 기능 자산을 해당 Scene 전용 폴더에 복제하지 마세요.

이 프로젝트는 여러 개발자의 Git 브랜치가 최종적으로 하나의 프로젝트로 merge되는 것을 전제로 합니다. 따라서 작업물을 다른 브랜치에서도 그대로 사용할 수 있도록 파일 경로와 참조 관계를 일관되게 유지하세요.

새로운 기능을 구현하라는 요청을 받으면 먼저 기존 프로젝트 구조에서 해당 기능이 들어갈 적절한 위치를 판단한 뒤 작업하세요. 기존 구조로 충분히 처리할 수 있다면 새로운 폴더 체계를 만들지 마세요.

작업 결과를 제시할 때 가능하면 생성 또는 수정되는 파일의 상대 경로를 함께 표시하세요.

예:

Assets/Scripts/Player/PlayerController.cs
Assets/Prefabs/Player/Player.prefab

이 프로젝트에서는 "각 개발자가 자신의 구조를 만드는 것"이 아니라 "모든 개발자가 동일한 하나의 Unity 프로젝트 구조 안에서 각자의 기능을 개발하는 것"을 기본 원칙으로 합니다.