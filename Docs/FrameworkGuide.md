# WhaleShark Framework 사용 가이드

[변경 요약과 검증 결과](FrameworkReview.md) · [프로젝트 시작하기](../README.md)

Unity 6000.6.4f1, Input System 1.20.2, Unity Test Framework 1.8.0과 프로젝트에 설치된 Odin Inspector를 사용한다. 검증 환경은 Windows 64비트, Unity CLI 1.3.0, Pipeline 1.1.0이다.

## 코드 맵

`Assets/Project` 아래에 런타임 소스 12개와 에디터 전용 소스 4개가 있다. 화살표는 데이터나 호출이 전달되는 방향이다.

```mermaid
flowchart TD
    Actions["InputSystem_Actions"] --> Input["InputManager"]
    Input -->|Move, Jump| Players["PlayerController2D / PlayerController3D"]
    Config["MoveConfig"] --> Players
    Players -->|RecordPress, Step| Jump["JumpState"]
    Jump -->|점프 허용 및 접지 상태| Players
    Players --> Body["Rigidbody2D / Rigidbody"]
    Input -->|UI/Cancel| Game["GameManager"]
    Game -->|PublishPause| Bus["EventBus"]
    Bus -->|PauseToggled| Game
    Game --> Scale["Time.timeScale"]
    List["빌드 씬 목록"] --> Choice["BuildScene"]
    Choice --> Loader["SceneLoader"]
    Loader --> Load["SceneManager.LoadSceneAsync"]
    Pool["SimplePool"] --> Member["PoolMember"]
    Member --> Hooks["IPoolable"]
```

| 네임스페이스 | 위치와 책임 |
| --- | --- |
| `whaleshark.Core` | [Scripts/Core](../Assets/Project/Scripts/Core). 매니저의 공통 기반, 입력, 이벤트, 씬 로드와 풀을 제공한다. |
| `whaleshark.Gameplay` | [Scripts/Gameplay](../Assets/Project/Scripts/Gameplay)의 컨트롤러와 점프 판정, [Core/GameManager.cs](../Assets/Project/Scripts/Core/GameManager.cs)의 게임 상태를 포함한다. |
| `whaleshark.Config` | [ScriptableObjects/Script](../Assets/Project/ScriptableObjects/Script). 이동 설정의 타입을 정의한다. 값은 [ScriptableObjects](../Assets/Project/ScriptableObjects)에 저장한다. |
| `whaleshark.Editor` | [Editor/SceneValidator.cs](../Assets/Project/Editor/SceneValidator.cs). 에디터 메뉴와 정적 검사 함수를 포함한다. |
| `whaleshark.Tests` | [Editor/Tests](../Assets/Project/Editor/Tests). 에디터 테스트와 Play 전환을 포함한 통합 테스트를 둔다. |

## 씬 구성

| 씬 | 배치와 용도 |
| --- | --- |
| [SampleScene](../Assets/Scenes/SampleScene.unity) | 카메라, Canvas의 Image, EventSystem이 있는 UI 씬. 현재 활성 빌드 씬이다. |
| [Test](../Assets/Scenes/Test.unity) | `InputManager`와 `GameManager`가 배치된 2D 씬. Player의 `PlayerController2D`가 [DefaultMoveConfig](../Assets/Project/ScriptableObjects/DefaultMoveConfig.asset)를 사용한다. |
| [3D](../Assets/Scenes/3D.unity) | `InputManager`가 배치된 3D 씬. `PlayerController3D`가 [MoveConfig3D](../Assets/Project/ScriptableObjects/MoveConfig3D.asset)를 사용한다. |

`Test`와 `3D`는 에디터에서 직접 열어 플레이한다. 씬 전환 대상으로 사용하려면 Build Profiles의 Scene List에 추가하고 활성화한다.

## 입력, 이동, 점프

| 코드 | 역할 |
| --- | --- |
| [Singleton](../Assets/Project/Scripts/Core/Singleton.cs) | Play 모드의 `Instance`는 기존 인스턴스를 찾거나 필요할 때 생성한다. 소유 오브젝트를 씬 전환 중 유지하고 중복 컴포넌트를 제거한다. |
| [InputManager](../Assets/Project/Scripts/Core/InputManager.cs) | 지정된 `inputActions` 또는 프로젝트 기본 Input Actions를 복제해 사용한다. `MoveInput`, `JumpPressed`, `JumpHeld`, `InteractPressed`를 노출한다. |
| [GameManager](../Assets/Project/Scripts/Core/GameManager.cs) | `SetPaused(bool)`과 `TogglePause()`로 일시정지를 제어한다. 정지 시 `Time.timeScale`을 0으로 설정하고 재개 시 저장한 배율을 복원한다. 진행 중에는 `gameTime`을 누적한다. |
| [PlayerController2D](../Assets/Project/Scripts/Gameplay/PlayerController2D.cs) | `Rigidbody2D`의 X축 이동과 수직 점프를 처리하고 `Physics2D.BoxCast`로 바닥을 찾는다. |
| [PlayerController3D](../Assets/Project/Scripts/Gameplay/PlayerController3D.cs) | `Rigidbody`의 XZ 평면 이동과 수직 점프를 처리하고 `Physics.BoxCastNonAlloc`으로 바닥을 찾는다. `rotateTowardsMovement`로 이동 방향 회전을 설정한다. |
| [JumpState](../Assets/Project/Scripts/Gameplay/JumpState.cs) | 컨트롤러별 점프 상태를 보관한다. `RecordPress`는 입력 시각을 기록하고 `Step`은 접지, 코요테 타임, 입력 버퍼, 남은 점프 횟수로 점프 허용 여부를 결정한다. |
| [MoveConfig](../Assets/Project/ScriptableObjects/Script/MoveConfig.cs) | 이동 속도와 공중 제어, 점프 충격량과 횟수, 접지 범위, 낙하와 짧은 점프의 중력 배율을 설정하는 ScriptableObject다. |

`InputManager`는 `Player/Move`, `Player/Jump`, `Player/Interact`, `UI/Cancel`을 찾는다. `UI/Cancel`은 `GameManager.Instance.TogglePause()`를 호출한다. `DisablePlayerInput()`으로 플레이어 입력을 끄고 UI 입력을 유지할 수 있다. UI는 `EnableUIInput()`과 `DisableUIInput()`으로 제어하며, `EnablePlayerInput()`은 UI도 켠다.

`InputManager`는 [프로젝트 입력 에셋](../Assets/InputSystem_Actions.inputactions)을 직접 켜거나 끄지 않는다. 재활성화하면 복제한 액션 맵 중 허용한 맵만 다시 켜고, 파괴 시 복제본을 정리한다. [Input System의 입력 판정 API](https://docs.unity3d.com/Packages/com.unity.inputsystem@1.14/api/UnityEngine.InputSystem.InputAction.html)에 따라 `JumpPressed`와 `InteractPressed`는 해당 프레임에 수행된 액션을, `JumpHeld`는 현재 눌림 상태를 읽는다. 한 프레임 안에 눌렀다 놓으면 `JumpPressed`만 참일 수 있다.

`CanReadPlayer`는 매니저가 활성화되고 플레이어 입력이 허용되며 시간 배율이 양수인 동안만 참이다. 컨트롤러는 입력을 읽을 때와 물리를 적용하기 전에 이 값을 확인한다. 차단을 확인하면 이동 입력과 대기 중인 점프를 지운다.

두 컨트롤러는 `Update`에서 입력을 받고 `FixedUpdate`에서 접지와 점프를 판정해 물리에 적용한다. `JumpState.Step`이 성공하면 위쪽 충격량을 적용한다. `maxJumps`는 지상 점프를 포함하며 0이면 점프가 비활성화된다. `coyoteTime`은 발판을 벗어난 뒤 지상 점프가 허용되는 시간이다. `jumpBufferTime`은 점프 입력을 보관하는 시간이며 0이면 다음 물리 틱에서 한 번 시도한다.

| 상황 | `JumpState.Step`의 결과 |
| --- | --- |
| `maxJumps = 0` | 지상에서도 입력을 버린다. |
| `maxJumps = 1` | 지상 또는 코요테 타임 안에서 한 번만 허용한다. |
| `maxJumps = 2` | 지상에서 한 번, 공중에서 한 번 허용한다. 발판을 걸어서 벗어나 유예 시간이 지났다면 공중 점프 한 번이 남는다. |
| 지면 검사 범위 안에서 도약 | 상승 중 바닥이 검출돼도 사용 횟수를 복구하지 않는다. 상승이 끝났을 때 다시 접지할 수 있어 낮은 점프도 처리된다. |
| 착지 직전 입력 | 남은 횟수가 없다면 보관 시간이 끝나기 전 착지할 때 사용한다. 보관 시간은 처음 눌렀을 때부터 센다. |

렌더링 프레임 수와 물리 틱 수가 다를 수 있어 유예 시간은 마지막 접지 시각을 기준으로 초 단위로 계산한다. 다른 엔진에서 같은 조작감을 구현한 사례로 [Godot의 코요테 타임 예제](https://kidscancode.org/godot_recipes/4.x/2d/coyote_time/index.html)가 있다.

Project 창에서 `Create > WhaleShark > Config > MoveConfig`로 설정을 만들고 컨트롤러의 `config`에 지정한다. 기본 2D 설정은 Ground 레이어, 3D 설정은 Default와 Ground 레이어를 검사한다. 바닥 콜라이더의 레이어를 `groundMask`에 포함하고 트리거를 끈다. 선택한 플레이어의 `showGroundCheck`를 켜면 Scene 뷰에서 검사 박스를 볼 수 있다. `groundCheck`를 지정하면 해당 Transform의 위치와 회전이 검사 기준이 된다.

두 컨트롤러는 16칸짜리 충돌 결과 배열을 인스턴스마다 재사용한다. 자신의 물리 본체, 트리거, 시작점에서 이미 겹친 충돌과 수직 벽을 제외하고 위를 향하는 법선을 찾는다. 검사 시작점을 올린 만큼 거리도 늘려 `groundCheckSkin`이 `groundCheckDist`보다 클 때도 바닥에 닿게 한다. 작은 영역에 콜라이더가 16개 넘게 겹칠 수 있는 씬은 바닥 전용 레이어로 범위를 좁히는 편이 좋다.

3D 예제에는 `Default` 레이어의 바닥이 있어 `MoveConfig3D`에 `Default`와 `Ground`를 모두 포함했다. 이 설정에서는 다른 `Default` 물체 위에도 설 수 있다. 캐릭터가 올라설 수 있는 물체만 분리할 때는 해당 레이어를 지정하고 마스크를 좁힌다. `jumpPower`는 충격량이므로 질량이 큰 캐릭터는 같은 값에서 낮게 뛴다.

## 씬 선택과 로드

[BuildScene](../Assets/Project/Scripts/Core/BuildScene.cs)은 씬의 전체 경로를 `Path`에 노출한다. 에디터에서 `GetPaths()`는 활성화된 빌드 목록 중 실제 씬 에셋이 있는 경로를 반환하고, 빌드에서는 씬 인덱스에 등록된 경로를 반환한다. `IsAvailable(path)`로 경로의 목록 포함 여부를 확인할 수 있다.

[SceneLoader](../Assets/Project/Scripts/Core/SceneLoader.cs)를 배치하고 Inspector의 `targetScene` 드롭다운에서 씬을 고른다. Play 모드에서 `선택한 씬 로드` 버튼은 `LoadSelected()`를 호출한다. [Unity 빌드 씬 목록](https://docs.unity3d.com/ja/current/ScriptReference/EditorBuildSettings-scenes.html)에서 경로를 읽어 [Odin ValueDropdown](https://odininspector.com/attributes/value-dropdown-attribute)에 표시한다. 같은 이름의 씬을 구분하기 위해 전체 경로를 저장한다. 경로가 바뀌거나 빌드에서 제외되면 Inspector에 경고가 표시되므로 다시 선택한다.

다른 컴포넌트에서도 `BuildScene` 필드를 선언해 같은 드롭다운을 쓸 수 있다. 아래 예제에서는 UI 버튼의 `On Click`에 `SceneButton.Open`을 연결한다.

```csharp
using UnityEngine;
using whaleshark.Core;

namespace whaleshark.Gameplay
{
    public sealed class SceneButton : MonoBehaviour
    {
        [SerializeField] BuildScene targetScene;

        public void Open()
        {
            if (!SceneLoader.TryLoad(targetScene.Path))
                Debug.LogWarning("씬 경로와 진행 중인 로드를 확인하세요.", this);
        }
    }
}
```

`TryLoad(sceneName, onProgress)`는 Play 모드에서 로드 가능한 씬을 받고 활성 로더가 준비된 경우 요청을 시작한다. 로드 중인 요청이 있으면 `false`를 반환한다. `Load(sceneName, onProgress)`는 시작 실패 시 경고를 남긴다. 로더가 활성 상태로 완료를 처리하면 콜백에 `1f`를 전달한다. 진행 상태는 인스턴스의 `IsLoading`으로 확인한다.

전환은 단일 씬 로드다. Unity의 [비동기 씬 활성화 동작](https://docs.unity3d.com/jp/current/ScriptReference/AsyncOperation-allowSceneActivation.html)을 고려해 활성화를 수동으로 보류하지 않는다. 진행률은 Unity가 보고한 값이며 매 프레임 일정한 간격으로 오르지는 않는다. 로더를 끄거나 파괴하면 진행률 통지가 중단된다. 이때도 실제 로드는 계속되므로 `operation.completed`가 도착할 때까지 새 로드 요청은 거부한다. 콜백이 예외를 던지면 Console에 기록하고 해당 콜백의 호출을 중단한다.

## 매니저 수명과 일시정지

`Singleton<T>.Instance`는 Unity 메인 스레드에서 사용한다. Play 모드 밖이거나 앱이 종료 중이면 `null`을 반환한다. 계층에 배치한 매니저는 `Awake`에서 자신을 루트로 분리한 뒤 `DontDestroyOnLoad`를 적용한다. 이 오브젝트의 자식도 함께 유지되므로 씬 전용 오브젝트를 매니저의 자식으로 두지 않는다. 중복 매니저가 발견되면 중복 컴포넌트만 비활성화하고 제거한다.

`GameManager.SetPaused(true)`는 정지 전 배율을 한 번 저장하고 0으로 바꾼 뒤 이벤트를 발행한다. 해제하거나 매니저를 끄면 자신이 정지시킨 배율만 복원한다. 정지 중 다른 코드가 이미 0이 아닌 배율로 바꿨다면 그 값을 유지한다. `isPaused`를 직접 대입하면 배율 변경과 이벤트 발행을 건너뛰므로 `SetPaused` 또는 `TogglePause`를 사용한다.

## 이벤트와 오브젝트 풀

[EventBus](../Assets/Project/Scripts/Core/EventBus.cs)의 이벤트는 발행 호출에서 동기적으로 전달된다. 활성 기간에만 수신하려면 `OnEnable`에서 등록하고 `OnDisable`에서 같은 핸들러를 해제한다. [도메인 다시 로드 설정](https://docs.unity3d.com/kr/6000.0/Manual/domain-reloading.html)과 관계없이 새 Play 세션의 `SubsystemRegistration`에서 정적 구독 목록을 비운다. `GameManager`는 이벤트가 발행된 도중 다른 구독자가 매니저를 꺼도 비활성 상태에서는 정지를 다시 적용하지 않는다.

| 이벤트 | 발행 API | 전달 값 |
| --- | --- | --- |
| `Hit` | `RaiseHit(Vector3 pos)` | 피격 위치 |
| `PauseToggled` | `PublishPause(bool on)` | 일시정지 여부 |
| `PlayerDied` | `PublishPlayerDied()` | 없음 |

[SimplePool](../Assets/Project/Scripts/Core/SimplePool.cs)의 Inspector에 `prefab`과 `warmCount`를 지정한다. `Awake`에서 미리 생성하고 `WarmUp(count)`로 추가 확보할 수 있다. `Spawn(pos, rot)`으로 대여한 호출자가 사용을 마칠 때 같은 풀에 `Despawn(go)` 또는 `TryDespawn(go)`으로 반환하고 참조를 놓는다. 반환 여부가 필요하면 `TryDespawn`을 사용한다. 풀을 잘못 지정하거나 이미 반환한 객체를 다시 넘기면 `false`를 반환한다.

프리팹 루트에 `IPoolable`을 구현하면 활성화 후 `OnSpawned()`, 반환 시 비활성화 전에 `OnDespawned()`가 호출된다. 대여별 초기화와 구독 해제를 이 콜백에 둘 수 있다. [PoolMember](../Assets/Project/Scripts/Core/PoolMember.cs)는 풀이 생성 시 붙이는 내부 컴포넌트로 소유 풀과 대여 상태를 추적한다.

`SimplePool`은 비활성 부모 아래에서 프리팹을 준비하고 위치와 회전을 지정한 뒤 활성화한다. 프리팹 루트에서 처음 발견한 `IPoolable` 한 개를 보관한다. 여러 컴포넌트의 초기화가 필요하면 루트의 구현체에서 각 컴포넌트로 전달한다.

[Unity 오브젝트 풀의 중복 반환 검사](https://docs.unity3d.com/ja/6000.0/ScriptReference/Pool.ObjectPool_1.Release.html)와 같은 문제를 처리하기 위해 소유 풀과 대여 상태를 확인한다. 여기에 대여 번호를 더해 `OnEnable`이나 `OnSpawned` 안에서 자신을 반환하고 즉시 재대여한 경우도 구분한다. 이때 바깥쪽 `Spawn`은 `null`을 반환하고 가장 최근 대여만 유효하다. 프리팹이 누락된 경우에도 `Spawn`이 `null`을 반환할 수 있다. 이전에 반환한 객체의 참조는 다시 사용하지 않는다.

## 씬 검사와 재현

`Tools > WhaleShark > Validate Active Scene` 메뉴는 [SceneValidator](../Assets/Project/Editor/SceneValidator.cs)의 `Validate(Scene, Action<string, Object>)`를 호출한다. 누락 스크립트, 같은 씬의 중복 매니저, 입력 액션, 이동 설정과 바닥 후보, 풀 프리팹을 검사한다. Console 경고에서 해당 오브젝트를 찾을 수 있다. 검사기는 비활성 오브젝트도 포함하며 씬을 수정하지 않는다. 바닥 후보 검사는 레이어와 트리거 등 설정을 확인한다. 실제 발밑의 거리나 표면 각도에 따른 접지 결과는 Play 모드에서 확인한다.

| 확인할 동작 | 재현 절차 또는 테스트 위치 |
| --- | --- |
| 이동, 접지, 일시정지 | `Test` 및 `3D`를 각각 열고 Play 모드에서 Move, Jump, Cancel에 바인딩된 입력으로 조작한다. 접지 문제가 있으면 레이어, 트리거, 검사 박스를 확인한다. |
| 코요테 타임과 점프 버퍼 | 발판을 벗어난 직후와 착지 직전에 점프를 입력한다. 상태 전이와 다중 점프는 [JumpStateTests](../Assets/Project/Editor/Tests/JumpStateTests.cs)에 있다. |
| 풀 반환, 씬 선택, 접지 필터, 검사 메뉴 로직 | [FrameworkEditorTests](../Assets/Project/Editor/Tests/FrameworkEditorTests.cs)에서 관련 조건을 재현한다. |
| 일시정지 소유권과 입력 재활성화 | [FrameworkPlayTests](../Assets/Project/Editor/Tests/FrameworkPlayTests.cs)는 Editor 테스트에서 `EnterPlayMode`로 전환해 동작을 다룬다. |

## 테스트 실행

Unity의 `Window > General > Test Runner`에서 EditMode의 `whaleshark.Tests`를 실행한다. 현재 프로젝트의 입력 업데이트 방식은 Dynamic이다. Play 모드에 진입하는 테스트 3개도 이 EditMode 묶음에 있다. 테스트 전에 작업하던 씬을 저장한다.

Unity CLI가 설치된 환경에서는 이 프로젝트를 연 Editor 하나를 그대로 둔 상태에서 프로젝트 루트의 PowerShell로 실행할 수 있다.

```powershell
$project = (Get-Location).Path
unity status --project-path $project --format json
$run = unity command test run --project-path $project --mode editor --filter whaleshark.Tests --async-tests true --format json | ConvertFrom-Json
$operationId = $run.operation.id
if (!$operationId) { $operationId = $run.data.result.operation.id }
if (!$operationId) { throw ($run | ConvertTo-Json -Depth 8) }
```

같은 PowerShell 창에서 아래 명령으로 완료 여부와 실패 목록을 확인한다. 도메인을 다시 로드하는 동안 연결이 잠시 끊기면 같은 ID로 상태를 다시 조회한다.

```powershell
unity command test status --project-path $project --id $operationId --detail failures --format json
```

`STATUS_NO_INSTANCES`이면 먼저 Unity 버전과 프로젝트 경로가 맞는지 확인한다. 이 프로젝트는 [패키지 목록](../Packages/manifest.json)에 `com.unity.pipeline` 1.1.0을 등록했다. Package Manager에서 이 패키지의 설치와 Editor 컴파일이 끝나면 `unity status`로 연결을 다시 확인한다. 별도 Editor를 추가로 열 필요는 없다.

### 검증 중 확인한 조건

초기 테스트의 에디터 검사 8개가 저장하지 않은 Test Runner 임시 씬에 추가 씬을 열려다 준비 단계에서 실패했다. [FrameworkEditorTests](../Assets/Project/Editor/Tests/FrameworkEditorTests.cs)가 테스트 전용 미리 보기 씬을 생성하고 종료 시 닫도록 수정한 뒤 같은 검사를 다시 실행했다. 회귀 사례를 추가한 최종 결과는 28개 통과다. 설치된 Performance Testing 패키지는 기본 동작으로 프로젝트 외부의 `Application.persistentDataPath`에 `TestResults.xml`을 기록할 수 있다. 이번 최종 검증은 프로젝트의 `Logs/WhaleSharkReview`로 별도 저장했다.

| 다시 확인할 경계 조건 | 기대 결과 |
| --- | --- |
| `OnSpawned`에서 같은 객체를 반환하고 즉시 다시 대여 | 바깥 대여는 `null`, 안쪽 대여만 활성 상태다. |
| 시간 배율 0.35에서 먼저 호출된 구독자가 매니저를 비활성화 | 뒤늦게 호출된 매니저가 정지를 적용하지 않고 배율은 0.35다. |
| 공중에서 점프를 예약한 뒤 `DisablePlayerInput()`을 호출하고 착지 | 2D와 3D에서 모두 자동으로 다시 도약하지 않는다. |
| `groundCheck`가 비어 있고 `groundCheckSkin = 0.2`, `groundCheckDist = 0.1` | 2D와 3D에서 모두 평지에 착지한 상태를 인식한다. |
| 씬 전환 중 원래 로더를 파괴한 뒤 새 전환 요청 | 기존 작업이 끝날 때까지 `TryLoad`는 `false`를 반환한다. |

## 기존 프로젝트에서 이전

기존 `WhaleShark.Core`, `WhaleShark.Gameplay`, `WhaleShark.Config`를 사용하는 C# 참조는 각각 `whaleshark.Core`, `whaleshark.Gameplay`, `whaleshark.Config`로 갱신한다. `GameManager`는 `whaleshark.Gameplay`에 있으며, 기존 `sceneLoader`의 새 클래스명은 `SceneLoader`다. 타입명을 문자열로 보관한 호출부도 새 이름으로 바꾼다. 이전 이름의 C# 별칭은 제공하지 않는다. `Singleton<T>`는 추상 기반 클래스이므로 컴포넌트가 필요하면 `GameManager : Singleton<GameManager>`처럼 구체 클래스를 사용한다.

`InputManager`, `GameManager`, 두 플레이어 컨트롤러, `MoveConfig`, `SimplePool`, `SceneLoader`에는 이전 타입을 연결하는 `MovedFrom`이 있다. 기존 씬과 프리팹의 스크립트 참조를 유지하려면 파일 이동 시 함께 있는 `.meta`를 보존한다. 이전 후 Inspector에서 스크립트, `config`, 입력 에셋과 바닥 레이어 연결을 확인한다. 로더를 Inspector에서 사용하는 씬은 `targetScene`을 지정한다.

기존 YAML의 일부 `m_EditorClassIdentifier`에는 이전 대소문자가 남아 있다. Unity에서 `MonoScript.GetClass()`로 확인한 3D 컨트롤러와 설정 타입은 각각 `whaleshark.Gameplay.PlayerController3D`와 `whaleshark.Config.MoveConfig`다. 새 스크립트의 기본 루트는 [EditorSettings](../ProjectSettings/EditorSettings.asset)에 `whaleshark`로 설정했다. 씬과 에디터 설정을 저장하는 과정에서 Unity가 3D 씬의 조명 두 개와 에디터 설정의 직렬화 형식도 갱신했다.
