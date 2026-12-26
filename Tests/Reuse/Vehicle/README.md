# 回声公路 · 车辆控制对照

**本轮建议采用 r24，保留现有动力学。** 2026-12-24 在本机 Unity 6000.7.1f1 编辑器的独立空工程做了 15 种情境、4 组控制器、各 2 次共 120 条记录。车辆模型、车身外廓、轴距、镜头和路形统一。以下是合成键盘与简化场景的测试结果。独立应用帧率、真人手感及 iPhone 延迟需另验。

|项目|原版|r24|Arcade 改接版|Arcade 重调版|
|---|---:|---:|---:|---:|
|同一操作规则，完成 4 次末段与 1 次全程|5/5|5/5|0/5|5/5|
|上述五次接近护栏的事件数|1|0|8|7|
|全程时间|83.94 s|82.77 s|125 s 超时|80.80 s|
|末段，观察延后 100 ms 时的最大横偏|2.47 m|1.32 m|超时|3.50 m|
|约 64 km/h 反打至车头开始回转|108 ms|108 ms|167 ms|125 ms|
|约 58 km/h 下坡刹停距离，坡度 8%|14.52 m|14.52 m|14.52 m|14.52 m|
|约 58 km/h 上坡刹停距离，坡度 8%|12.24 m|12.24 m|12.34 m|12.34 m|
|编辑器平均每步耗时|0.402 µs|0.405 µs|41.530 µs|41.441 µs|

重调开源版上桥较快，但较慢换键时末段横偏可达 3.70 m。原版开源操控风格在相同按键规则下多次撞墙后无法脱困。四组刹停后最后一秒位移均不超过 0.2 mm。步耗时包含车辆计算，开源组还包含物理场景步进和坐标投影。首 24 步、输入生成、渲染与日志计时已排除。这是编辑器里测得的经过时间，无法用于推断帧率。

## 怎么看结果

- 03 保留同一时序的按键回放。全程回放 A 用原车生成，r24 在 7.5 s 时横偏差已超过 1 m，回放结束只走到 577 m。回放 B 用 r24 生成，原车最终只到 482 m。车辆离开原轨迹后，后续换键点会错过弯道。该结果只说明旧回放与新车的适配性。
- 04 完整保留 03 测项并增加两类测试。第一类先在直道给油到同一目标速度再施加同一组短动作，入刹速度差最多 0.135 km/h，反打起速差 0.216 km/h。第二类为相同观察、瞄准和油刹规则下的闭环模拟，每 100–167 ms 决策一次，根据每辆车的实际位置选键。该组规则相同，实际按键允许不同。只有测试器使用前方路形，车辆控制器不会收到推荐路线。两种车体在闭环时的自有回放和重放结果一致。
- 统一近栏事件按车体水平投影进入距栏 6 cm 的范围计算，离开至少 35 cm 后才可重新计次。与游戏的撞击计数分列。编辑器手工步进不会派发常规碰撞回调。[Unity 的 PhysicsScene.Simulate 说明](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/PhysicsScene.Simulate.html)
- 在 `Evidence/Reuse/Vehicle` 查看 `report-04.txt`、`summary-04.csv`、`trace-04.csv` 和 `Views/`。两次试验的非耗时汇总 60 对完全相同。图片是隔离场景诊断图，用同一追尾镜头、简化材料与测试路面。Arcade-end 记录超时地点，其余视图的 0、1、2 分别代表 1,252、1,360、1,468 m。
- 提交来源、授权和修改明细见 [来源及取舍](SOURCES.md)，上游许可保留在同目录。

## 本地复测

在 ALTITUDE 根目录，使用未占用的 Sandbox 名称。首条只生成新临时工程并做离线编译，每次只运行一个 Unity 批处理进程。原主工程不会被写入。

```sh
python3 Tests/Reuse/Vehicle/prepare.py SandboxNext
/Applications/Unity/Hub/Editor/6000.7.1f1/Unity.app/Contents/MacOS/Unity -batchmode -quit -projectPath "$PWD/.work/Reuse/Vehicle/SandboxNext" -executeMethod Altitude.Reuse.Probe.Run -vehicleRender 1 -vehicleRepeats 2 -logFile "$PWD/Evidence/Reuse/Vehicle/unity-next.log"
python3 Tests/Reuse/Vehicle/analyze.py .work/Reuse/Vehicle/SandboxNext/Results/*
shasum -a 256 -c Evidence/Reuse/Vehicle/fixed.sha256
```

`Inputs/` 已保存全部固定输入，可直接重跑。若需从零重制，先执行 `python3 Tests/Driving/Keys/variants.py release sample current r24` 生成两种车体的原始全程回放，已存在时复用，再用 `python3 Tests/Reuse/Vehicle/tapes.py` 生成末段并校验四份输入。均使用给定车体与路线版本。首次离线编译中缺少本地 NETStandard.Library.Ref，第二次缺少 ManagedKernelModule，已改用本机 Unity 自带参考程序集。首两份失败日志保留。
