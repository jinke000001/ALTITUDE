# 雪碗回转运动模型

入口在 [SkiRun.cs](../../Assets/Altitude/Slalom/SkiRun.cs)。每秒固定走 120 步，使用游戏自己的时间累积器。只负责运动状态，地形采样、旗门计分、镜头及动画由主程序处理。

| 调用或读数 | 含义 |
|---|---|
| Reset(s, offset, speed, heading) | 默认从静止起步。s 为水平里程米，offset 向右为正，speed 为沿表面速度 m/s，heading 为相对落线朝向弧度。 |
| Step(steer, pitch, push, brake, slope, kick) | steer 在 ±1 内，右倾为正。pitch 后仰为正，前倾为负。右键 push 收身，左键 brake 制动，均为 0 到 1。slope 为下降高度除以水平距离，向下为正。kick 默认零，在起跳唇传一次向上速度 m/s。 |
| ClearInput() | 暂停或失联时清掉储存的身体压力，保留位置和惯性。 |
| Heading + Slip | 相对坡面落线的实际行进方向。人物与雪板朝向取 Heading。 |
| Edge、Weight、Tuck、Plough、Powder | 换刃与重心为有符号量，后三个值为 0 至 1。前倾加强抓刃，右键更偏减阻。离中线 16 米开始进入软雪，25 米到边。 |
| Grounded、Lift、LiftSpeed | 接地、离雪高度和相对雪坡的升降速度。坡度突然变陡时可自然腾空。连续传入正 kick 只触发一次。 |
| Landing、Impact | 落地冲击会随时间衰减，撞到坡边的强度只在当步有效，建议每个显示帧取最大值。 |

在项目根目录运行 `Tests/Slalom/run ski-01`，编号请用未使用的英文或数字。测试使用 [独立 QA 固定输入](../../Evidence/Reuse/Mountain/input-v1.csv) 时会额外输出 14,400 步逐帧比对数据。[自测记录](../../Evidence/Slalom/ski-live1/check.log) 的 1,150 米、15 个内线门为人工设计的模拟坡，直滑、初学者和高速输入仅用于参数比较。具体游戏路线和真机手感待单独复验。

## 游戏接入

首版六参数 `Step` 保留原样，用于均质雪面和同参数对照。实际路线按 120 Hz 调用 `StepTrail`。`trackCenter` 是当前水平里程上已压实雪辙的横向中心，以米计，偏右为正。建议在相邻旗门之间用 `Mathf.SmoothStep(lastX,nextX,t)` 对横移插值，起点和终点补 0。坡度可由地形解析计算或在相邻采样点之间连续插值。把坡度切成每 10 米一个台阶会产生额外的小跳。

```cs
ski.StepTrail(a.Turn, a.Pitch, a.Gas, a.Brake, grade, trackCenter, kick, a.Keys);
```

- 来自键盘时传 `a.Keys=true`。A 或 D 提供离散左右方向，W 收身，S 制动。按住时先给 40% 的刃角目标，持续 1.08 秒后用 0.43 秒升至满值，松开、反向和 ClearInput 都会重新计时。触控和体感保留连续转向。
- 横向偏差 1 米内没有额外雪阻，3.5 米外全量，中间平滑变化。速度以 m/s 计，全量雪阻为 `0.8 × [0.18 + min(1.4, 0.82 × (v/25)²)]` m/s²。只增加接地时的阻力，不自动改方向或发放秒数奖励。
- `Tests/Slalom/robust trail-01 --trail` 运行雪辙、键盘、三档灵敏度、地形和跳跃检查。省略末项复算均质雪面。`--variants` 在 .work 中暂存一个替换阻力项的模型，复算探索阶段的雪辙宽度、键盘输入和四种门距对照。每次使用不同编号。
- [正式模型回归](../../Evidence/Slalom/trail-live/check.log) 以 1,150 米和 15 个门的合成坡作为同一测试输入。模拟转向响应、噪声和 33–100 ms 输入等待均为假设值。24 组标准灵敏度、66.7 ms 设定下，高速绕旗中值 46.76 秒，持续直线收身 49.42 秒，无操作 58.88 秒。该结果只说明这条合成坡的线路取舍。实际游戏坡面、视觉引导、设备延迟与真人手感另测。
