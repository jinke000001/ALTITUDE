# 翼装进阶候选 · 双岸归航

原双石门主线、飞行方程、悬崖、开伞时间、风场和草甸都保留。进阶线的前半段走两道石门的右侧外肩。过第二道后先松手再按住拉伞。朝南飞时左是东岸大弧，右是西岸近线。第三标二选一，之后飞越赤弓桥，沿西岸折回草甸。每个标只认从正面穿过。偏出中心的窄带延用原罚时，偏离太远或过第三标时尚未充满伞才复位。

## 接入范围

- 仅新增 `RidgeCourse.cs`、`RidgePilot.cs`、`Integration/RidgeWingsuit.cs` 至与 Wingsuit 相同的程序集。前者负责关门、碰撞与恢复，第二份只在自动回放的 Assist 里用，第三份是 AeroSport 适配。原 `WingMotion`、`WingPilot`、`StoneLine`、`WingsuitPhysics` 和 `Wingsuit` 保持原样。其他文件仅供测试。
- Stages 只在进阶线选中时创建 `new RidgeWingsuit(studio,valley,log)`，原主线仍走 Wingsuit。两条线分别存成绩。计时模式的 FlyHud 已能绘制两个航标。若开放练习，在 AviationUI 中也让 `course is RidgeWingsuit` 时显示 Alternate。Cockpit 中按现有 Wingsuit 同样更新 RidgeWingsuit.PullHint 和 FlareHint，避免手机出现键盘提示。结算精准穿越改为使用此分支 Route.Core 与 Route.Marks.Length。Sector 在第二、第四标各记一次。地图可从 StoneLine.Leap、Route.Marks[0..4].Centre 和 StoneLine.Meadow 连线，另从第二标经 Route.WestGate.Centre 到第四标。
- 回放选 `-altBranch east`、`west` 或 `sprint`。冲刺走西岸并在过第二标后多保留两秒自由飞行。错误注入选 held、dive、wait。数字按键另加 `-altKeys 1`。玩家仍靠操作选路，开伞前不会被锁向任一路径。
- 第二标之前复位使用原型的安全自由飞行姿态。第三标之后直接恢复在最近通过的标上方，保持前面记分与选线。通过两次等时的脱离赛程的 120 Hz 开伞预演得到水平稳定的速度和位置。仅在救援调用，预演不进入比赛计时、输入回放或过门计数。世界和正式程序集没有被测试程序写入。

## 复测

在项目根目录执行 `python3 Tests/WingRidge/run.py <新标签> 0.1.32/weaving old view stage coarse lag wood rescue misuse pull`。运行结果与源码指纹在 Evidence/Headwaters/wing-标签，隔离编译目录在 .work/Headwaters/wing-标签。SouthSurvey.txt 固定了 0.1.32 的南部地表求高方法。0.1.43 引入三角水面与岩石后，不应仅替换这两份二进制数据。另用 `view sweep` 比较备选门位。

- C# 9 绑定编译包含原 Discipline、AeroSport、FieldAudio、WingView、Wingsuit 及 Unity 托管程序集。运行时基于离线向量数学和原地形三角形、桥面及障碍物函数。脚本只在临时测试副本中替代实际渲染、音频、日志、文件入口等依赖。旧 Trial 对照只换成现版起跳风场，再与实际 Wingsuit.Step 和 Assist 核对。
- adapter.csv 记录旧线、两岸、冲刺和故障恢复。对每一场另起一个客户端，仅向其 Step 输入记录到的按键并对应恢复，不调用它的 Assist。双端要求所有位置、净空、标记状态完全相同。sink 为接触前一步估计，精确碰地数据在 attempts.csv。
- coarse.csv 模拟每 150、200、250、300、400 毫秒决策，0、100、200 毫秒输入延迟，起飞后马上操作或等待 3 秒，两套中立区阈值。按键只允许开、关或反向，粗双轴分成五档。所有模拟都读取自身状态做闭环决策，模拟操作不代表真人体验或手机延迟。
- view.csv 从真实 WingView 提取相机公式，以 60 Hz 投影至 16∶9 和 16∶10，复用 AeroSport 的相机防挡逻辑。firstSeen 是该段开始到第一次进入 HUD 范围的秒数。bothVisible 是第三区两标同时可见的总秒数。idle 只在分岔后前两秒松开转向。这里核对的是几何投影，实际提示文字、伞衣遮挡、颜色和镜头手感仍需独立版观察。
- attempts.csv、passes.csv 和各个轨迹文件记录门位、按键、开伞、触地与失误。每秒 120 步，轨迹每 6 步另加事件采样。名为 wood 的低层试验对应西岸。pull 为东岸、woodDelay 为西岸的延迟开伞。默认三组回放约 90–100 秒，赌晚开伞可以更快。极限测试西岸晚 5 秒约 82 秒，晚 6 秒两岸均未及时完成充气。

## 留存的失败

第一版后半程失败要从第二标重飞，在最后一标重生时超过 150 秒测试时限。初版 16∶10 过第二道时东岸标落在画外，慢按键有一场在圈外落地。保留 wing-first、wing-coarse、wing-sight、wing-visibility 等原始记录。修正只涉及进阶线的门位、界面提示和恢复。没有加风、迁移角色、加速积分或改变已有空中物理。
