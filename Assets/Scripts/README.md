# Hand Spell System — 交互逻辑架构说明

> 项目：FusionSyncHandGestureVR  
> 技术栈：Photon Fusion 2 · XR Interaction Toolkit · XR Hands · Unity 2022+  
> 最后更新：2026-05-07

---

## 一、系统概览

本系统实现了 **VR 手势 → 轨迹识别 → 元素判定 → 魔法阵显示（网络同步）→ 法术激活** 的完整交互链路，支持单手与双手法术，并通过 Photon Fusion 2 在多人联网场景中同步所有关键状态。

核心玩法：画出 4 种元素法阵（Fire / Wind / Water / Earth），再做对应手势（Beam / Blast / Projectile / Shield），触发 16 种不同风格的 PixPlays VFX 特效。法阵画出后持续显示 10 秒，期间可随时用任意手势触发对应特效。

### 整体数据流

```
XR Hands / StaticHandGesture（硬件 & XRI）
    │  UnityEvent 回调
    ▼
HandInput                    ← NetworkBehaviour，感知层
    │  C# 事件（本地 InputAuthority）
    │  RPC（跨客户端广播）
    ▼
MagicManager                 ← MonoBehaviour，全局路由中枢
    ├──▶ MagicCircleDisplay  ← 按元素显示对应法阵（网络同步，持续 10s）
    └──▶ SpellBehaviour 子类 ← 触发层：校验条件、构建 SpellPayload、广播 FireEffects()
                                    │
                                    ▼
                             ISpellEffect 组件（效果层，与触发层完全解耦）
                                 ├── *VfxEffect    ← VFX 生成（网络同步）
                                 ├── *SfxEffect    ← 音效（挂在 VFX Prefab 上，随 Spawn 同步）
                                 └── *DamageEffect ← 伤害判定（与 VFX 解耦）
```

### 脚本文件夹结构

```
Assets/Scripts/
├── Core/
│   ├── GlobalState.cs          HandSide / HandPose / HandJoint 枚举
│   ├── MagicElement.cs         MagicElement 枚举 + GestureToElement 映射
│   └── AutoDestory.cs          通用计时销毁工具
│
├── Gesture/
│   ├── GestureRecognition.cs   轨迹识别算法（2D 角度特征匹配）
│   ├── HandInput.cs            手部输入核心组件（NetworkBehaviour）
│   └── TrailResult.cs          轨迹识别结果数据包
│
├── Spell/
│   ├── SpellBehaviour.cs       法术行为抽象基类（触发层）
│   ├── SpellPayload.cs         触发→效果层数据包
│   ├── ISpellEffect.cs         效果层组件接口
│   ├── BeamBehaviour.cs        双手气功波法术触发逻辑（ThumbsUp × 2）
│   ├── BlastBehaviour.cs       单手掌心爆炸法术触发逻辑（PalmOpen）
│   ├── ProjectileBehaviour.cs  单手食指发射法术触发逻辑（GunPoint）
│   ├── ShieldBehaviour.cs      双手护盾法术触发逻辑（Fist × 2）
│   │
│   └── Effects/                ← 效果层（每种效果独立组件，按需挂载）
│       ├── BeamVfxEffect.cs        Beam VFX 生成 + 持续位置同步
│       ├── BeamDamageEffect.cs     Beam 持续路径伤害判定
│       ├── BlastVfxEffect.cs       Blast VFX 生成
│       ├── BlastDamageEffect.cs    Blast 一次性范围伤害判定
│       ├── ProjectileVfxEffect.cs  Projectile VFX 生成
│       ├── ProjectileDamageEffect.cs Projectile 独立飞行伤害判定
│       ├── ShieldVfxEffect.cs      Shield VFX 生成 + 持续跟随 + 立即 Despawn
│       └── ShieldBlockEffect.cs    Shield 激活期间格挡状态
│
├── Combat/
│   ├── CombatManager.cs        伤害上报 & 血量管理
│   ├── CombatTargeting.cs      统一目标筛选 / 自身过滤 / 命中上报工具
│   └── SpellTrigger.cs         按 Projectile 飞行时间移动的伤害触发体
│
├── Network/
│   ├── MyNetworkPlayer.cs      网络玩家基础行为
│   ├── NetworkPlayerPrefabShowing.cs  玩家外观网络同步
│   └── NetworkVfxController.cs VFX 网络同步控制器
│
├── UI/
│   ├── MagicCircleDisplay.cs   元素法阵显示组件
│   └── HealthBarUI.cs          血条 UI
│
└── Manager/
    └── MagicManager.cs         全局法术路由管理器（双手支持）
```

---

## 二、触发层 / 效果层分离架构

### 核心思想

`SpellBehaviour`（触发层）只负责"判断是否触发"和"计算触发数据"，不直接播放任何效果。效果由挂载在同一 GameObject 上的 `ISpellEffect` 组件（效果层）负责。

```
[同一 GameObject]
├── ProjectileBehaviour    ← 触发层：校验 GunPoint 手势、Raycast 算 Target、构建 SpellPayload
├── ProjectileVfxEffect    ← 效果层：接收 Payload、生成 VFX（当前已实现）
├── ProjectileSfxEffect    ← 效果层：播放音效（待实现，挂在 VFX Prefab 上更简单）
└── ProjectileDamageEffect ← 效果层：按飞行时间创建伤害触发体（当前已实现）
```

**扩展音效**：在 VFX Prefab 上直接挂 `AudioSource`，设置为 Awake 自动播放。VFX 通过 `Runner.Spawn()` 在所有客户端生成，AudioSource 随之自动播放，无需额外 RPC——这是最轻量的网络同步音效方案。

**扩展伤害 / 状态**：新建 `*DamageEffect` 或 `*BlockEffect : MonoBehaviour, ISpellEffect`，把伤害数值、判定范围、格挡倍率等战斗参数放在 Effect 自己的 Inspector 字段中。触发层只提供 Source / Target / Duration / HandInput 等施法数据，避免把战斗参数塞进 VFX 或触发路由。

### SpellPayload — 触发→效果数据包

```csharp
public struct SpellPayload
{
    public MagicElement Element;      // 当前法阵元素，用于效果层选取对应 Prefab / 音效
    public Vector3      Source;       // 技能起点（世界坐标）
    public Vector3      Target;       // 技能终点（世界坐标）
    public float        Duration;     // Projectile：由 distance/speed 计算；其他留 0
    public HandInput    HandInput;    // 携带网络引用（Runner / InputAuthority / Object）
    // Beam 专用：每帧返回最新 (Source, Target) 的委托
    public Func<(Vector3 src, Vector3 tgt)> LivePositionProvider;
}
```

### ISpellEffect — 效果层接口

```csharp
public interface ISpellEffect
{
    void OnSpellActivate(SpellPayload payload);   // 技能触发时（一次）
    void OnSpellUpdate(SpellPayload payload);      // 持续型法术每帧调用（一次性法术空实现）
    void OnSpellDeactivate();                      // 手势结束时（清理资源）
}
```

---

## 三、Prefab 挂载结构

```
NetworkRig.prefab
└── SpellSystem.prefab
    ├── HandInput_Left           [HandInput]
    ├── HandInput_Right          [HandInput]
    ├── MagicCircle              [MagicCircleDisplay]
    └── BehaviourContainer       [MagicManager]
                                 ┌─────────────────────────────────────┐
                                 │ [BeamBehaviour]                      │
                                 │ [BeamVfxEffect]        ← Effects/    │
                                 │ [BeamDamageEffect]     ← Effects/    │
                                 ├─────────────────────────────────────┤
                                 │ [BlastBehaviour]                     │
                                 │ [BlastVfxEffect]       ← Effects/    │
                                 │ [BlastDamageEffect]    ← Effects/    │
                                 ├─────────────────────────────────────┤
                                 │ [ProjectileBehaviour]                │
                                 │ [ProjectileVfxEffect]  ← Effects/    │
                                 │ [ProjectileDamageEffect] ← Effects/  │
                                 ├─────────────────────────────────────┤
                                 │ [ShieldBehaviour]                    │
                                 │ [ShieldVfxEffect]      ← Effects/    │
                                 │ [ShieldBlockEffect]    ← Effects/    │
                                 └─────────────────────────────────────┘
```

`StaticHandGesture` 节点通过 **UnityEvent** 调用 HandInput 的公开方法，作为 XR 手势检测的触发入口。

> ⚠️ **注意**：`SpellCaster` 组件已被 `MagicManager` 取代，若 GameObject 上仍挂有 SpellCaster，请将其移除以避免事件重复订阅。

---

## 四、各模块详解

---

### 4.1 MagicElement（元素系统）

**脚本**：`Core/MagicElement.cs`

| 元素 | 对应轨迹手势 | 法阵样式 |
|------|-------------|---------|
| `Fire` | `circle_cw` / `circle_ccw` / `spiral_ccw` | 火焰法阵 |
| `Wind` | `hline_lr` / `hline_rl` / `vline_ud` / `vline_du` | 风元素法阵 |
| `Water` | `delta` / `nabla` / `zeta` | 水元素法阵 |
| `Earth` | `square_cw` | 大地法阵 |
| `Unknown` | — | 法术声明为 Unknown 时接受任意元素 |

---

### 4.2 GlobalState（全局枚举定义）

**脚本**：`Core/GlobalState.cs`

```csharp
public enum HandSide  { Left, Right }
public enum HandPose  { None, PalmOpen, Fist, GunPoint, ThumbsUp }
public enum HandJoint { Wrist, Palm, IndexTip, IndexProximal }
```

---

### 4.3 HandInput（核心感知层）

**脚本**：`Gesture/HandInput.cs` | **基类**：`NetworkBehaviour`

#### 公开事件

| 事件 | 触发时机 | 监听方 |
|------|----------|--------|
| `OnTrailRecognized` | Trail 识别成功，**仅 InputAuthority** | MagicManager |
| `OnPoseEnter` | 手势进入，**仅 InputAuthority** | MagicManager |
| `OnPoseExit` | 手势退出，**仅 InputAuthority** | MagicManager |
| `OnMagicCircleShow` | 显示法阵，**所有客户端**（RPC 同步） | MagicManager |
| `OnMagicCircleHide` | 隐藏法阵，**所有客户端**（RPC 同步） | MagicManager |

#### 网络策略

```
[Networked] LoadedGesture / CurrentPose   → 所有客户端可见
RpcRecordPoint / RpcClearDrawing          → 同步轨迹线（All）
RpcShowMagicCircle / RpcHideMagicCircle   → 同步法阵显示（Proxies）
C# 事件（Trail / Pose）                   → 仅 InputAuthority 本地执行
```

---

### 4.4 GestureRecognition（轨迹识别算法）

**脚本**：`Gesture/GestureRecognition.cs`

对采集的 2D 轨迹点序列（局部坐标系）进行识别，返回 `Gesture_Meta`：

#### 可识别手势

| 分类 | 手势 | 元素映射 |
|------|------|---------|
| 圆形/螺旋 | `circle_cw` / `circle_ccw` / `spiral_ccw` | **Fire** |
| 直线（1段）| `hline_lr` / `hline_rl` / `vline_du` / `vline_ud` | **Wind** |
| 折线（3段）| `delta` / `nabla` / `zeta` | **Water** |
| 折线（4段）| `square_cw` | **Earth** |
| 其他折线 | `gamma` / `lambda` / `pi` / `fish_r` / `diamond_cw` / `sigma` | 未映射 |
| 3D运动 | `push` / `pull` | 未映射 |

---

### 4.5 MagicManager（全局路由层）

**脚本**：`Manager/MagicManager.cs`

- 订阅左右手 `HandInput` 的所有事件
- 独立追踪每只手的 `loadedElement` 和 `currentPose`
- Trail 识别成功后启动 10s 计时器（`CircleExpireTimer`），到期自动隐藏法阵
- `TryActivateSpell()` 匹配法术 → `spell.Execute()` → `OnExecute()` → `FireEffects()`

---

### 4.6 SpellBehaviour（触发层基类）

**脚本**：`Spell/SpellBehaviour.cs`

#### 子类必须声明

```csharp
public abstract MagicElement RequiredElement { get; }  // Unknown = 接受任意元素
public virtual  HandPose     TriggerPose     { get; }  // 单手触发手势
public virtual  bool         IsTwoHanded     { get; }  // 默认 false
// 双手时使用：
public virtual HandPose LeftTriggerPose  { get; }
public virtual HandPose RightTriggerPose { get; }
```

#### 子类生命周期

```
Execute() 注入 handInput / trailResult
    └─▶ OnExecute()          ← 子类实现：校验条件、计算位置、构建 SpellPayload
            └─▶ FireEffects(payload)   ← 广播给所有 ISpellEffect.OnSpellActivate()

每帧 Update()                ← 子类自行实现（如 BeamBehaviour 广播 OnSpellUpdate）

OnDeactivate()               ← 自动广播给所有 ISpellEffect.OnSpellDeactivate()
                                子类重写后需调用 base.OnDeactivate()
```

---

### 4.7 内置法术详解

所有法术的 `RequiredElement = Unknown`（接受任意元素）；VFX 风格在效果层根据 `payload.Element` 选取，实现 4 元素 × 4 手势 = 16 种特效组合。

---

#### BeamBehaviour — 双手气功波（触发层）

| 属性 | 值 |
|------|----|
| `IsTwoHanded` | `true` |
| `LeftTriggerPose` / `RightTriggerPose` | `ThumbsUp` |

**Inspector 字段**（触发层）：`maxBeamDistance` / `cooldownDuration`（默认 3s CD）

**VFX 层（BeamVfxEffect）Inspector 字段**：`firePrefab` ~ `earthPrefab` / `scale` / `duration`

**伤害层（BeamDamageEffect）Inspector 字段**：`damagePerTick` / `tickInterval` / `beamRadius` / `hitMask`

Beam 激活期间，`BeamBehaviour.Update()` 持续把当前 `Source → Target` 广播给所有 Effect。`BeamDamageEffect` 按 `tickInterval` 对当前 Beam 路径做 SphereCast，只有路径实际命中带 `MyNetworkPlayer` 的目标时才调用 `CombatManager.ReportHit()`。

---

#### BlastBehaviour — 单手掌心爆炸（触发层）

| 属性 | 值 |
|------|----|
| `TriggerPose` | `PalmOpen` |

**Inspector 字段**（触发层）：
- 各元素 `ElementConfig.isSpawnOnGround`（落地生成开关）
- `blastDistance` / `groundRayLength`
- `palmFacingTolerance`（手心与 Camera 朝向夹角容差，默认 45°）
- `palmUpThreshold`（手心 Y 轴朝上最低阈值，默认 0.5）

触发方向：Camera→手心 在 XZ 平面的投影（归一化）。

**VFX 层（BlastVfxEffect）Inspector 字段**：`firePrefab` ~ `earthPrefab` / `duration` / `radius` / `scale`

**伤害层（BlastDamageEffect）Inspector 字段**：`damage` / `radius` / `hitMask`

Blast 是一次性爆发效果，没有飞行过程。`BlastDamageEffect` 在激活瞬间以 `payload.Source` 为中心做 OverlapSphere，一次性命中范围内玩家，并通过 `CombatManager.ReportHit()` 上报伤害。

---

#### ProjectileBehaviour — 单手食指发射（触发层）

| 属性 | 值 |
|------|----|
| `TriggerPose` | `GunPoint` |

**Inspector 字段**（触发层）：`projectileSpeed`（默认 7.5 m/s，duration 由 distance/speed 自动算）/ `maxDistance`

**VFX 层（ProjectileVfxEffect）Inspector 字段**：`firePrefab` ~ `earthPrefab` / `radius` / `scale`

**伤害层（ProjectileDamageEffect）Inspector 字段**：`damage` / `triggerRadius`

Projectile 的 VFX 和伤害判定并行响应同一份 `SpellPayload`：
- `ProjectileVfxEffect` 只负责播放飞行特效。
- `ProjectileDamageEffect` 使用 `Source → Target` 和 `Duration` 创建 `ProjectileDamageTrigger`。
- `SpellTrigger` 按 `Duration` 沿路径移动，并在每个物理步对上一位置到当前位置做球形 Sweep 检测。只有路径实际命中带 `MyNetworkPlayer` 的目标时才调用 `CombatManager.ReportHit()`；如果飞行结束仍未命中目标，则直接销毁，不造成伤害。

---

#### ShieldBehaviour — 双手护盾（触发层）

| 属性 | 值 |
|------|----|
| `IsTwoHanded` | `true` |
| `LeftTriggerPose` / `RightTriggerPose` | `Fist` |

**Inspector 字段**（触发层）：`playerTransform`（盾牌跟随节点）/ `yOffset`（Y 轴偏移）

重复触发时自动先广播 `OnSpellDeactivate` 清理旧盾再激活新盾。

**VFX 层（ShieldVfxEffect）Inspector 字段**：`firePrefab` ~ `earthPrefab` / `radius` / `scale` / `duration`

**格挡层（ShieldBlockEffect）Inspector 字段**：`blockedDamageMultiplier`

Shield 不造成伤害。`ShieldBlockEffect` 在激活时设置施法者 `MyNetworkPlayer.IsBlocking = true`，手势结束或 Shield 被替换时恢复为 false。所有伤害仍统一进入 `MyNetworkPlayer.RpcTakeDamage()`，由玩家自身根据 `IsBlocking` 结算格挡；默认 `blockedDamageMultiplier = 0`，即完全格挡。

> Scale 机制：ShieldVfx 内部以 `Radius` 驱动 localScale（`_RadiusFactor × Radius`），故传入 `radius × scale`，`NetworkedScale` 固定为 `Vector3.one`。

---

### 4.8 MagicCircleDisplay（元素法阵显示）

**脚本**：`UI/MagicCircleDisplay.cs`

根据 `TrailResult.element` 选择并实例化对应预制体，在世界空间显示魔法阵。`Hide()` 先触发 `"Close"` 动画，延迟 `closeAnimDuration` 秒后销毁实例。

> **网络同步**：由 `HandInput.SyncShowMagicCircle()` / `SyncHideMagicCircle()` 通过 RPC 在所有客户端触发。

---

## 五、完整交互时序

```
StaticHandGesture Enter → HandInput.OnDrawTrailBegin()
每帧 HandInput.Update() → RecordPoint() → RpcRecordPoint()（所有客户端同步轨迹线）

StaticHandGesture Exit → HandInput.OnDrawTrailEnd()
    └─▶ GestureRecognition → TrailResult
        ├─▶ OnTrailRecognized → MagicManager（存储 loadedElement，启动 10s 计时）
        └─▶ SyncShowMagicCircle()（本地 + RPC 广播法阵显示）

StaticHandGesture → OnXxxEnter()
    └─▶ OnPoseEnter → MagicManager.TryActivateSpell()
            └─▶ spell.Execute()
                    └─▶ OnExecute()（校验 + 计算位置）
                            └─▶ FireEffects(payload)
                                    ├─▶ VfxEffect.OnSpellActivate()  ← VFX 生成
                                    ├─▶ SfxEffect.OnSpellActivate()  ← 音效（待实现）
                                    └─▶ DamageEffect.OnSpellActivate() ← 独立伤害判定

StaticHandGesture → OnXxxExit()
    └─▶ OnPoseExit → spell.OnDeactivate()
            └─▶ 广播 ISpellEffect.OnSpellDeactivate()（所有效果层清理）

10s 超时 → SyncHideMagicCircle()（本地 + RPC 广播法阵隐藏）
```

---

## 六、网络同步策略总览

| 数据 | 同步方式 | 覆盖范围 |
|------|----------|----------|
| 轨迹点（LineRenderer）| `RpcRecordPoint` | 所有客户端 |
| `LoadedGesture` / `CurrentPose` | `[Networked]` 属性 | 所有客户端 |
| 魔法阵 显示/隐藏 | `RpcShowMagicCircle` / `RpcHideMagicCircle`（Proxies）| 所有客户端 |
| 法术路由（Trail/Pose 事件）| C# 事件 | 仅 InputAuthority（本地） |
| VFX 特效生成 | `Runner.Spawn()`（NetworkObject）| 所有客户端 |
| 音效 | VFX Prefab 上的 `AudioSource`（随 Spawn 自动播放）| 所有客户端 |
| Blast 伤害判定 | `BlastDamageEffect` 本地 OverlapSphere → `CombatManager.ReportHit()` → `RpcTakeDamage()` | Shared 模式下由施法者本地命中、目标玩家扣血 |
| Beam 伤害判定 | `BeamDamageEffect` 本地按 tick 对当前 Beam 路径 SphereCast → `CombatManager.ReportHit()` → `RpcTakeDamage()` | Shared 模式下由施法者本地命中、目标玩家扣血 |
| Projectile 伤害判定 | `ProjectileDamageEffect` 本地创建 `SpellTrigger`，命中后 `CombatManager.ReportHit()` → `RpcTakeDamage()` | Shared 模式下由施法者本地命中、目标玩家扣血 |
| Shield 格挡 | `ShieldBlockEffect` 设置本地玩家 `IsBlocking`，`RpcTakeDamage()` 在目标玩家端按格挡状态结算 | Shared 模式下由目标玩家自身状态决定是否扣血 |

**设计原则**：视觉/听觉表现全部网络同步；游戏逻辑（法术路由、状态机）只在 InputAuthority 本地执行，保证权威性。

---

## 七、扩展指南

### 新增效果组件（推荐方式）

```csharp
// 示例：添加音效效果
public class ProjectileSfxEffect : MonoBehaviour, ISpellEffect
{
    [SerializeField] AudioClip[] elementClips; // 4 种元素各一个音效

    public void OnSpellActivate(SpellPayload payload)
    {
        // 直接在 VFX Prefab 上挂 AudioSource 更简单（随 Runner.Spawn 自动同步）
        // 此处适用于只有本地施法者听到的 UI 反馈音
        AudioSource.PlayClipAtPoint(elementClips[(int)payload.Element], payload.Source);
    }
    public void OnSpellUpdate(SpellPayload payload) { }
    public void OnSpellDeactivate() { }
}
// 挂到 BehaviourContainer 的对应 GameObject，无需修改 ProjectileBehaviour
```

### 新增单手法术

```csharp
public class IceBehaviour : SpellBehaviour
{
    public override MagicElement RequiredElement => MagicElement.Water;
    public override HandPose     TriggerPose     => HandPose.Fist;

    protected override void OnExecute()
    {
        var palm = handInput.GetJointPosition(HandJoint.Palm);
        if (palm == null) return;

        FireEffects(new SpellPayload
        {
            Element   = trailResult.element,
            Source    = palm.position,
            Target    = palm.position + palm.forward * 5f,
            HandInput = handInput,
        });
    }
}
// 配套创建 IceVfxEffect : MonoBehaviour, ISpellEffect 挂到同一 GameObject
```

### 新增双手法术

```csharp
public class MyTwoHandBehaviour : SpellBehaviour
{
    public override bool        IsTwoHanded      => true;
    public override MagicElement RequiredElement  => MagicElement.Unknown;
    public override HandPose    LeftTriggerPose  => HandPose.PalmOpen;
    public override HandPose    RightTriggerPose => HandPose.PalmOpen;

    protected override void OnExecute()
    {
        // leftHandInput / rightHandInput 分别访问双手数据
        FireEffects(new SpellPayload { Element = trailResult.element, HandInput = handInput });
    }
}
```

### 新增手势类型

1. 在 `Core/GlobalState.cs` 的 `HandPose` 枚举添加新项
2. 在 `Gesture/HandInput.cs` 添加对应的 `OnXxxEnter/Exit()` 公开方法
3. 在场景对应 `StaticHandGesture` 节点的 UnityEvent 中绑定该方法

### 新增元素类型

1. 在 `Core/MagicElement.cs` 的 `MagicElement` 枚举添加新项
2. 在 `MagicElementMapper.FromGesture()` 的 switch 中添加映射
3. 在 `UI/MagicCircleDisplay.cs` 和各 `*VfxEffect` 组件中添加对应 Prefab 字段

---

## 八、关键设计原则

**触发/效果解耦**：SpellBehaviour 子类只关心"什么时候触发"和"从哪里打向哪里"；VFX、SFX、伤害各自由独立的 ISpellEffect 组件负责。添加新效果只需新建组件并挂载，零改动触发层。

**音效同步策略**：在 VFX Prefab 上挂 `AudioSource`（PlayOnAwake = true），利用 `Runner.Spawn()` 天然的全客户端同步，无需额外 RPC——是 3D 空间音效最轻量的网络方案。

**职责分离**：HandInput 只感知和广播；MagicManager 只做路由；SpellBehaviour 子类只判断触发条件；ISpellEffect 组件只执行效果——四层互不侵入。

**网络边界清晰**：`[Networked]` 属性同步持续状态（适合新玩家加入补帧）；RPC 同步一次性视觉事件（轻量及时）；游戏逻辑仅在 InputAuthority 本地执行，避免权威性冲突。
