# 来源及取舍

## ArcadeVehicle 仅用于隔离评估

上游为 HappySapeta/ArcadeVehicle，提交 `1d38a1a84e8ed9febecdfde20576aabe6124bf46`，Unity 2022.3.12f1。保留仓库内的原始 MIT 通告，版权年份为 2023，原文没有列出姓名。[原始许可](https://github.com/HappySapeta/ArcadeVehicle/blob/1d38a1a84e8ed9febecdfde20576aabe6124bf46/LICENSE) [本地许可](ArcadeVehicle-LICENSE.txt)

- 只改接了 VehicleMovement 的前进四驱路径。保留扭矩曲线、传动比、换挡阈值、内外轮差速、纵横向摩擦调整、转向辅助、转动稳定力矩及空气阻力设置。原预制体只从内存读取控制器和轮胎参数，未导入车模或预制体。原仓库的脚本未直接执行。[控制器原文](https://github.com/HappySapeta/ArcadeVehicle/blob/1d38a1a84e8ed9febecdfde20576aabe6124bf46/Assets/Scripts/Vehicle/VehicleMovement.cs) [参数出处](https://github.com/HappySapeta/ArcadeVehicle/blob/1d38a1a84e8ed9febecdfde20576aabe6124bf46/Assets/Prefabs/Vehicle.prefab)
- 本地 `ArcadeProbe.cs` 统一在 120 Hz 接收外部数字命令。移除旧轴、空格、W/S、方向键和 Shift 轮询，禁用倒档、氮气、烧胎和未参与最终轮端扭矩的缓存逻辑。刹车直接控制四轮。Arcade 组保留原先的速度相关转向、制动时漂移力矩。ArcadeR24 组用 r24 升降速率和速度相关前轮角上限替换原转向滤波，同时按轮角缩放辅助力矩并取消额外漂移力矩。因此这两组的差异涉及多处调校，不能单独归因于数字滤波。
- 两组用折云山 ZY4 对应的 2.57 m 轴距、0.349 m 车轮半径和统一外廓。重心、轮距、惯量、悬架和碰撞体按本地坐标设置。上游 AntiRollBar 引用了 peko 的 Unity-Car，EasySuspension 引用了 Unity-Technologies/VehicleTools 且有编辑态行为，均未纳入运行工程。车身使用 Unity 原生刚体与四个轮胎碰撞器。[Unity 车轮参数说明](https://docs.unity3d.com/6000.0/Documentation/Manual/class-WheelCollider.html)
- 上游 TrackBuilder 用首尾相连的 Catmull-Rom 路点及最近点索引估算进度，编辑器绘图时还会改变路点朝向。本作使用点到点的 EchoRoute 和 MountainPath，将连续路面和护栏放入同一隔离测试场景。[上游路线逻辑](https://github.com/HappySapeta/ArcadeVehicle/blob/1d38a1a84e8ed9febecdfde20576aabe6124bf46/Assets/Scripts/Utility/TrackBuilder.cs)
- 维护成本包含四个 WheelCollider、刚体状态、悬架标定、道路碰撞网格和回放兼容。原开源主脚本没有 UI 外部依赖，但要求两层旧输入管理，且在多个函数中直接读取按键。此次不引入到主工程。[上游输入逻辑](https://github.com/HappySapeta/ArcadeVehicle/blob/1d38a1a84e8ed9febecdfde20576aabe6124bf46/Assets/Scripts/Vehicle/VehicleInputController.cs)

## 只读参考

- Jorge-Barbosa1/unity-racing-game，提交 `1ba783f4574d6aae7e9245bd461ea0a3fd685f03`，根目录 MIT。PlayerController 在 Update 同步旧输入、四轮驱动、转向动画曲线和 UI。TimePerLap 使用两个无先后约束的布尔标志，并按对象名计圈。保留现有物理步与赛段顺序。无任何代码或素材进入测试工程。[车辆](https://github.com/Jorge-Barbosa1/unity-racing-game/blob/1ba783f4574d6aae7e9245bd461ea0a3fd685f03/Assets/Scripts/PlayerController.cs) [计圈](https://github.com/Jorge-Barbosa1/unity-racing-game/blob/1ba783f4574d6aae7e9245bd461ea0a3fd685f03/Assets/Scripts/TimePerLap.cs) [许可](https://github.com/Jorge-Barbosa1/unity-racing-game/blob/1ba783f4574d6aae7e9245bd461ea0a3fd685f03/LICENSE)
- TUM-VT/Sumonity-BicycleModel，提交 `50bb8164a4377349a199d0be954133a622000ed1`。脚本与动画为 CC BY 4.0，另列 Pixel 车体和 MakeHuman 人物来源。BicyclePhysicsController 在水平面使用运动学单轨模型直接更新位置，有随速度变化的前轮转角和按油门转动的曲柄。BicycleLeanAnimator 独立平滑侧倾，BicycleInput 还引用 BicycleSumoController 和额外 SUMO 类型。现有速降车保留原创分件，后续可参考轮速、踩踏与侧倾分开处理的思路。未复用车手、车体、动画、代码。[运动](https://github.com/TUM-VT/Sumonity-BicycleModel/blob/50bb8164a4377349a199d0be954133a622000ed1/Scripts/BicyclePhysicsController.cs) [侧倾](https://github.com/TUM-VT/Sumonity-BicycleModel/blob/50bb8164a4377349a199d0be954133a622000ed1/Scripts/BicycleLeanAnimator.cs) [许可与来源](https://github.com/TUM-VT/Sumonity-BicycleModel/blob/50bb8164a4377349a199d0be954133a622000ed1/LICENSE)

三个仓库均按精确提交树与 Git 文件对象校验。明细在 `Evidence/Reuse/Vehicle/Review/file-audit.csv`。没有第三方声音、地图、角色或车辆美术资源进入本地测试工程。
