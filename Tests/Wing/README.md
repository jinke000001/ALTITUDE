# 穿石门 · 离线复查

游戏候选为 `Revision/WingMotion.cs` 和 `Candidate/WingPilot.cs`。后者只输出测试轴值，手动模式不调用。旧 `Candidate/WingMotion.cs` 专为复现伞降拉头方向错误保留。不要同时编译两份物理类。原作气动文件位于 `Assets/Altitude/Adapted/WingsuitPhysics.cs`，与已审核 Mountain Game 3a27a04 的源码逐字节相同，MIT 许可随游戏保存在 `Assets/StreamingAssets/Credits/Mountain-Game-MIT.txt`。

在项目根目录执行以下已测试的入口。证据目录按标签新建，重跑需更换标签。

```sh
python3 Tests/Wing/run.py accepted --full --revision
python3 Tests/Wing/verify.py accepted
```

首轮用 Unity 6000.7.1f1 的两个托管程序集和 C# 9 编译候选，随后以原 QA 的 MathShim 和 .NET 10 运行数值试验。脚本不启动 Unity。`--live` 可替代 `--revision` 检查后续主程复制到 `Assets/Altitude/Motion` 下的同名文件。地图默认来自 `Evidence/0.1.18/firn-b/surface.bin`，可用 `--surface` 传入新地图。原始气动基准取 `Evidence/Reuse/Mountain/05-fixed-b/flight.csv`。这两项本地证据需要在复测时保留。

- 起点 (542,690,1170)，左右以当前前进方向为准。第一门 (212,450,704)，第二门 (97,329,388)。门的横向净空取 ±39 米，高度取中心下 50 至上 48 米。通过两门并向南越桥后解锁开伞。试验将草甸中心 (-270,65,-165) 半径 47 米内调平，42 米内判定落区。地形采用网格三角插值与水面高度，不含后加的石柱、树林和其他渲染几何。
- `checks.log` 检查 14,400 步基准、方向、单重力、重置、误触、充气和接地。`field.csv` 给出固定延迟、扰动、阵风与失误结果。`response.csv` 将输入后 50、100、200 毫秒状态与无输入对照。阈值取横滚 0.5 度、航迹角 0.1 度或速度差 0.1 米每秒。均为数值状态，不反映手机网络、上屏和玩家反应。
- `entry.csv` 测第一门。lift 模式采用 1.5 米每秒起跳上升气流。`simple.csv` 单独使用按距离触发的按键脉冲。four 模式有四次上拉和两次转向，short 省略最后两次上拉，late 延迟动作，wide 将转向时长误差由 ±34 扩至 ±100 毫秒。所有行均为模拟输入，不能据此估计真人通关率。

`Step` 固定 120 Hz。外层先采样气流并调用 `SetWind`，未设置时默认为无风。过门后需要 3 步松手和 22 步按住，开伞后第 233 步充满。不要给角色附加第二重力。碰撞由世界比较前后位置并把修正后的角色中心、法向与落区资格传入 `Touch`。方向保持为入射方向，接地后速度归零，接地前速率和相对地面下沉速率取 `TouchSpeed`、`TouchSink`。
