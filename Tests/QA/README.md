# 独立包上屏与内存核验

在 Mac 的 `ALTITUDE` 根目录运行。仅使用 Python 3、Xcode 和本机 macOS 27 的工具。每次采集用新目录。关闭 Unity 编辑器及录屏，接电，保持屏幕、画质、路径及电源模式一致。

```sh
python3 -B -m unittest discover -s Tests/QA -v
python3 Tests/QA/metal.py probe --out Evidence/QA/probe-new
```

探针会短暂显示一个独立 Metal 小窗口。它把自己的 `MTLDrawable.presentedTime` 与外部逐帧采集比对，故意插入两次停顿。单测里的时间序列为合成数据。两项均不计入游戏成绩。

## 固定版本与断点续测

运行前核验项目根目录下的 `Builds/<版本>/ALTITUDE.app`、包名、可执行文件、版本和 `Evidence/<版本>/app.sha256` 完整文件集。启动后再校验整包散列。哈希会预读文件，首轮仅代表本次新进程的第一轮，系统缓存状态未知。只允许向 `Evidence/QA` 下未占用的目录采集，路径不能穿过软链接。

以下命令为未执行示例。在项目根目录用 `plan` 预览，带 `--out` 才创建计划。0.1.6 只开放拉力，0.1.7 至 0.1.9 另开放 `plane-tour`。从 0.1.10 起可在新计划 `--routes` 后追加 `bike-tour`。未指定路线时只启用拉力。每份计划固定版本、整包和清单哈希、启动方式、限帧策略、三条路线、两档渲染和窗口或全屏的 12 个组合。

```sh
python3 Tests/QA/matrix.py plan --app Builds/0.1.8/ALTITUDE.app --routes rally plane-tour
d=Evidence/QA/lake-study-new
python3 Tests/QA/matrix.py plan --app Builds/0.1.8/ALTITUDE.app --routes rally plane-tour --out "$d"
python3 Tests/QA/matrix.py next --out "$d" --case plane-tour-native-window
python3 Tests/QA/matrix.py report --out "$d" --save
```

`next` 只启动一份游戏，在同一进程中跑首局和三局复测。省略 `--case` 时选择下一个尚未尝试的已启用组合。退出码 1 为成绩未达标，2 为证据不齐或无下一组，3 为待复核。启动监听可能错过第一帧，因此即使四局定量门槛都过也会保留复核状态。运行中断后先确认旧进程已退出。不要在同一台机器并行采集多组。下列恢复示例均未运行。

```sh
python3 Tests/QA/matrix.py recover --out "$d" --case plane-tour-native-window
python3 Tests/QA/matrix.py next --out "$d" --case plane-tour-native-window --retry
python3 Tests/QA/matrix.py report --out "$d" --json
```

- 若有完整 `capture.json` 缺分析报告，先用 `recover` 离线重算。采集中断、失败或主动重测时使用 `--retry`，整组新起进程。不会合并前后不同进程的局数，也不会覆盖先前记录。普通 `report` 只读，`--save` 每次新建编号报告。报告保留全部尝试，首页计数按各组合最新一次的四局门槛，先前失败须一起复查。
- 已单独录好完整 1+3 时，可用 `adopt --out "$d" --case plane-tour-native-window --source Evidence/QA/<独立采集目录>`。只引用版本、显示、路线和画质均相符的原始证据。每次读取复核八个文件的散列，来源文件不能移动或改写。旧版单圈、混合画质和录像采集不能录入。
- JSON 按局保留首尾内存、实测尺寸、上采样器、热状态、失焦与遮挡时段、长帧所在位置和前后 200 ms 失焦事件。窗口数据采用游戏约 120 ms 轮询时记录的变化，未知窗口与被遮挡分开，失焦不等于被遮挡。启动首帧漏采、热状态、失焦、遮挡、疑似同点复现均应复查。四局不会覆盖 30 分钟长跑、画面或 iPhone 验收。
- 0.1.8 首个受控帧可能在首个物理步前仍标记 `keys`。仅当它是第一局唯一一条零米首帧、其余全为目标自动控制时，报告保留该帧的时间和源标注，另列复核项。其他来源混合视为证据不齐。
- 0.1.13 的木道巡游必须在 `survey` 中声明 `deck tour=True`，四次均经过木板。木道和土坡的交互骑行单列。若仅有 `initial_presentation_may_have_been_missed`，表示启动时的附加监听时机不确定。可用下文直接启动方式另测首帧。独立报告中的 `startup` 分别记录首次看到上屏、首次游戏日志和发车时间。

## 两组六组测试和一小时持续运行

以下示例未运行。先用 `plan` 指向实际冻结版本和新目录。给 `batch` 加 `--preview` 只列顺序，去掉后才会依次启动游戏。每个组合一个新进程，六个窗口组合共 24 局，六个全屏组合另 24 局。每组只选从未尝试的组合，遇到缺证据会停止。已记录的低帧结果保留，继续下一组。中断后先查 `report`，按上文恢复或复测，再用同一条批量命令续跑。

```sh
d=Evidence/QA/matrix-new
python3 -B Tests/QA/matrix.py plan --app Builds/0.1.30/ALTITUDE.app --routes rally bike-tour plane-tour --out "$d"
python3 -B Tests/QA/matrix.py batch --out "$d" --group window --preview
python3 -B Tests/QA/matrix.py batch --out "$d" --group full --preview
python3 -B Tests/QA/matrix.py report --out "$d" --save
python3 -B Tests/QA/endurance.py preview --matrix "$d" --case rally-native-window --out Evidence/QA/hour-new
```

长测单独使用新目录，把 `preview` 改成 `run` 并加 `--save` 才会运行并归档比较报告。默认同一进程 62 局，受控时间合计和首末实时间隔均须达到一小时。时长不足保留为证据不全。逐局统计上屏间隔，另比较首末轮 100–400 米同一路段的内存和上屏分位数、首尾五分钟与逐分钟内存。单条固定路线不能覆盖切换、真实手机和手动长玩。已有完整采集时用 `report` 只读汇总，用 `recover` 离线重建分析，均不会重开游戏。

0.1.29 起可在独立的 `metal.py run --path rally` 命令末尾加 `--mirror off` 关闭湿路和车后反射做对照。0.1.31 起用 `--coat off` 仅关闭车后反射相机。两项默认均不传，每次换新目录。正式矩阵和长测排除这些诊断设置。0.1.29 和 0.1.30 未记录反射是否实际启用，0.1.31 起核对 `mirror=active` 和 `env=rear`。

三档各跑一局时，可用 `python3 -B Tests/QA/coat_review.py A1 B1 C B2 A2`，将字母换成 `Evidence/QA` 下按先后排列的五个目录名。A 为默认，B 为 `--coat off`，C 为 `--mirror off`。单圈数据单独列出，不能替代 1+3。工具按同一进程的 Metal 统计分开计算实际呈现与被跳过帧的 GPU 时间，只配对各局中时间重叠的完整区间，另列五局采样密度相差不超过 5% 的结果。窗口或负载不同、数据不足时不作性能归因。GPU 时间无法推算实际显示帧率。

用 `python3 -B Tests/QA/pacing.py coat-31-rear-b` 可独立核对实际显示间隔。参数为 `Evidence/QA` 下一个或多个目录名。脚本将受控阶段的原始 Metal 记录与 `presented.csv` 逐行核对，并按局报告 P95、P99 各自超限多少帧、窗口状态、GPU 工作和上屏等待。缺少连续覆盖的局不计算成绩。分组以内屏最高频率为参照，容差 0.1 毫秒，不能据此确定面板瞬时刷新率或卡顿原因。跨局比较须另查版本、应用散列、画质、焦点和电源条件。仅供诊断。

## 追随镜头

在单局自动驾驶、巡游或重放中同时给游戏传 `-altRecord 1 -altLensLog 1`。正常结束后可运行 `python3 -B Tests/QA/lens_review.py 0.1.30/freeze-a 0.1.30/freeze-b 0.1.30/restart` 复核故障注入和固定路线。此命令只读本地证据。第一组是已知旧时钟故障，预期退出 1。缺数据或重放不一致返回 2，需目视复核返回 3。

核验逐步输入、镜头帧号、时间步长、状态和冲线帧。拉力和试车场检查整车包围盒，0.1.43 起的轻型机检查两翼、机头、机尾和上下界共八点，其他项目只记录主角中心。`nearest_border` 标出最近屏幕边界、像素余量、帧号和里程。仍需看实际画面确认遮挡。短重放和带 `-altLimit` 的全程限时截段标记为 `partial`。截段核对末步距离和时间，保留最后驾驶帧，不计完整完赛。实际应用的引擎时钟和更新时间不同，不应将任一当作上屏帧率。

带 `-altRoots 1 -altGrid 1` 的拉力截图可用 `python3 -B Tests/QA/tree_roots.py 0.1.35/roots 0.1.36/roots` 复核。旧版预计返回 1。脚本对照实际三角面与镜头方向上的 Glade 树根，边界外只报告和最近网格边缘的高度差。包含被遮挡的树，不覆盖整个场景。对照同一赛道里程的原始截图确认可见性。

## 五项运动的日志回归

以下命令只读列出的本项目日志，在项目根目录执行。首条使用 0.1.13 两个模拟骑行记录，第二条比较 0.1.11 两次同包重放，第三条复查 0.1.15 的滑雪键盘片段。退出游戏后再运行，确保轴日志已写完。

```sh
python3 -B Tests/QA/sports.py 0.1.13/carve-a 0.1.13/slope-b
python3 -B Tests/QA/sports.py --repeat 0.1.11/wall-4 0.1.11/wall-4-repeat
python3 -B Tests/QA/snow_gates.py 0.1.15/real-controls
```

- 每个参数是 `Evidence` 下的一个版本和一份记录。只读取版本清单、`events.tsv`、`frames.csv`、`axes.csv` 和可选 `phone.csv`，向标准输出打印汇总。只凭清单无法证明运行时程序未被更换。保留建包与启动审计。
- 五项检查按 120 Hz 物理步核对来源、输入范围、进度、计时、碰撞、复位、分段和重试。游戏需要开启 `-altRecord`。骑行只统计游戏上报的超过 6 米的落地。未标出持续至少 60 秒的静置区间时，不推断漂移。`neutral-start` 和 `neutral-end` 的 `tick` 分别是首个纳入和首个排除的物理步。
- 退出码 1 表示发现矛盾，2 表示证据不足，3 表示五项各有至少三次带分段的非自动输入完赛并含明确重试，仍待实机复核。`pilot`、`tour`、`replay` 分开统计，不算作玩家。即使有 `motion` 或 `touch` 字段，也无法单凭日志确认是真实 iPhone。
- `--repeat` 以相同输入、版本和显示设置比较两次独立重放，逐步动态和终点结果一致才返回 0。比较输入参考文件的误差另列。渲染帧数和文件逐字节相同均独立报告。
- `snow_gates.py` 按短线 15 道雪门或北脊全程 83 道雪门，逐步求交并核对横差、擦杆、内槽、分段、救援和总计。全程第 17–22、43–48 门按离滑手更近的一对旗门判定，一次只计一门。退出码 1 表示发现矛盾，2 表示未完赛或数据不齐，3 表示已完赛且待复查。雪门位置、宽度或分段规则改变后须重新核对常量。
- 0.1.16 起独立核对雪门内外和擦杆次数。横差绝对值等于 5.5 米仍算通过。漏门只在计时模式每门加 1.5 秒。复位独立计数。个人纪录按规则和项目分隔，对照前次纪录和本局记录资格。只检查日志中声明的决定，不读实际偏好文件。
- 0.1.33 起按 `begin` 中的 `full` 区分短线与全程，分别核对计时点和个人纪录。短线长 1790 米。全程长 14560 米，分段线在 4400 和 8800 米，测速点在 14249 米。带 `seek-metres` 或 `partial` 的试跑不计完整完赛。手柄动作 11 必须发生在菜单、四轴清零并等待回正时。显示被阻止的时段内不能发车或恢复。
- `challenge` 将单次启动的五项计时成绩、左右两个方向均有输入的成绩、个人纪录写入资格分开统计。另列自由练习、纯手机、混用和重试。更换输入源时，下一物理步须清除旧输入并回中。缺失轴日志时只检查可见的成绩和速度，保留未完赛验证状态。

## 飞行、开伞与巡游

从项目根目录读取已退出的独立包记录。自动复查需要游戏参数 `-altRecord 1 -altGrid 1`。以下为离线用法示例。

```sh
python3 -B Tests/QA/air_tracks.py 0.1.23/broad
python3 -B Tests/QA/air_tracks.py 0.1.24/thermal
python3 -B Tests/QA/tour_review.py 0.1.23/loop-d
python3 -B Tests/QA/sports.py 0.1.22/strike-c 0.1.22/catch-c
python3 -B Tests/QA/air_tracks.py --wing-reference
```

- `air_tracks.py` 配对 `axes.csv` 和 `fly.csv`，逐步重算航门、桥上或桥下、误过与逆向、碰撞、救援位置、开伞与接地条件。两份 CSV 都从第 0 步开始，事件中的 tick 表示已走完的步数。第一个物理步清输入可以与全新开始同时发生。仅飞行标志的最低位表示复位，其余三位依次为开伞中或完成、已安全着陆、碰撞。触地检查采用速度归零前的记录。
- 精度区外、宽门内的通过在计时赛增加 1.5 秒。0.1.21 起每次救援另计 2 秒。分段和终点分别复核当时已生效的罚时。`metal.py` 用 `--path wing` 选择翼装，兼容旧参数 `wings`。巡游独立复核，不计作玩家完赛。
- 0.1.41 起的冰川源头飞行使用 `-altRun river -altRecord 1 -altGrid 1`。应用退出后用 `air_tracks.py` 检查 44 门，按第 20 门锁定分支，在第 8、23 门复算分段。`river-triangles.bin` 记录真实渲染网格。脚本对照飞行中心与 8 个机体采样点，分别统计近景、山体、上游水面、下游水面、岩冰和障碍掩码的最高表面。点检无法排除相邻采样点或两个物理步之间的穿模，差值超过 3.5 厘米时需要复查。0.1.41 和 0.1.42 的瀑布碰撞采用连续高度公式，渲染面存在插值差。
- `tour_review.py` 复查机体、双翼、桥洞、相机与视线。0.1.21 和 0.1.22 用固定路线与实际里程重建。此后须有逐步记录，默认按西侧路线逐步对照。旧版 `0.1.21/loop-b` 是两次穿山的已知失败。`surface.bin` 和 `obstacles.bin` 是高度网格，无法精确还原每个渲染三角面。碰撞、近边、栅格分歧和缺证据均需逐项复核。报告返回 1 表示矛盾，2 为缺证据或未完，3 为完成后待复核。
- `--wing-reference` 复核早期固定候选的汇总和 10 Hz 航迹。可选 `--fixture` 仅读本地已有的旧版隔离样本。以下 .NET 示例未运行，务必选择新的证据名。首条运行开伞和着陆边界断言，第二条对比第一门前的上升气流。气流测试使用 0.1.23 静态世界和模拟控制，最小净空从起跳满两秒后开始统计，触碰检查从第一步生效。

```sh
python3 -B Tests/QA/wing_boundaries.py wing-new
python3 -B Tests/QA/wing_lift.py lift-new --wind 1.5 1160 1090 810 730 --wind 9 1170 1140 1030 870
```

## 主控与成绩的隔离复测

以下为未运行的命令示例。指定新的证据目录名。脚本从列出的固定提交提取原版控制、计时和保存方法。通过本地 .NET 编译，只在 `Evidence/QA` 中使用临时工程并保留测试散列、编译和结果日志。

```sh
python3 -B Tests/QA/record_boundary.py save-before --version 0.1.18 --probe
python3 -B Tests/QA/record_boundary.py save-after --version 99ce13a --probe
python3 -B Tests/QA/record_boundary.py save-single --version 99ce13a
python3 -B Tests/QA/record_boundary.py atlas-check --version 0.1.26 --probe
```

普通组包含单独按键、无键盘时单独使用手机、失联后恢复、切换设备、失焦、分段和计分。加 `--probe` 时另测同帧冲突与两份成绩同时读到旧纪录的情形，任一断言不符会以非零退出。0.1.18 对应 `b32a42c`，早于 `99ce13a` 的修复。键盘、手机、动力学、当前时间和偏好文件均为模拟。每个运动编号模拟 30 分钟，不代表真实运行时长、真机稳定性或跨进程落盘验证。

0.1.25 起，`MenuBoundary.cs` 以模拟回调驱动原版 `MenuEdges`，核对连续四次短按、山图与数字直达、同帧手机确认、雪鞍站接力、失联回正后重试。还须用 Mac 窗口验证系统和 Unity 是否确实送达每次按键。

0.1.42 起，`LengthBoundary.cs` 在短线和全程切换时比对已加载路线与送给手机的状态。早期版本沿用两参数调用，只核对运动项目和画面状态。此项覆盖 Mac 端主控，手机收包、显示和触控仍需单独验证。

对支持全程的版本，`LengthBoundary.cs` 另查长短线切换、重新加载、计时和访客偏好隔离。此测试只在内存里替代地形与驾驶员，即使通过，实机仍可能无法载入地图。0.1.33 的初次构建已在 `first-berm` 留下这类失败。

`--focus` 使用真实控制方法和模拟窗口信号。它同时检查失焦、窗口完全遮挡、恢复后首次输入，以及失焦再回到前台之间没有任何一次画面更新的情况。若版本含 `CanPlay` 属性，另用模拟观测位验证该属性。原生窗口识别、真实键盘分发和桌面焦点仍须另测。历史版本会因缺乏保护而失败，首次失败日志应予保留。

`--activation` 包含 `--focus`，另在重回前台的首帧注入 Return、R、P 或 Escape。比赛不得继续或重开，下一次明确操作仍应生效，菜单允许主动发车。0.1.36 存在上述风险，0.1.37 加入保护。以下示例命令未运行，输出目录名须换成尚未使用的名字。

```sh
python3 -B Tests/QA/record_boundary.py fresh-key-edge --version 0.1.37 --probe --activation
python3 -B Tests/QA/pace_trace.py pace-recheck --version 0.1.36 0.1.32/saddle 0.1.32/snowfield 0.1.34/crosswind 0.1.36/pursuit
```

追时对照只接收无罚秒、无复位的计时自动驾驶或重放。脚本把每个 10 米点首次过线的时间与指定版本的 `PassTimes` 比较，另测一帧物理步差、零差和延迟失效。保存的 `trace.log` 中每张截图的预期时间差以 120 Hz 步数表示，负数代表领先。须另对照实际截图。临时编译和执行均不连接 Unity 或玩家存档。

## 手机离线隔离测试

下面为未运行的命令示例，单独测试 `InputGate` 的 7 个运动或练习编号、两种模拟横握、触控、切换、重连和原始姿态冻结。它不启动游戏、网络或手机。

```sh
mkdir -p .work/QA/PadStates
xcrun swiftc -swift-version 5 -module-cache-path "$PWD/.work/QA/PadStates/modules" -o .work/QA/PadStates/check Tools/Phone/Mac/InputGate.swift Tests/QA/PadStates.swift
.work/QA/PadStates/check
```

## 手动手机与上屏联合采集

以下为未运行示例。仅在明确安排手机验证时选择手动采集。第一条会新启动一份固定独立包，正常退出后再执行第二条。

```sh
python3 -B Tests/QA/metal.py run --launchservices --app Builds/0.1.24/ALTITUDE.app --path manual --phone-session --quality native --out Evidence/QA/phone-play-0.1.24
python3 -B Tests/QA/sports.py QA/phone-play-0.1.24
```

默认关闭。显式选择 `--phone-session` 时传入 `-altGuest 1 -altRecord 1`，仅支持 0.1.14 起的手动模式。日志保存在所选本地目录，含手机姿态、按键与游戏输入，不会自动截图和录制视频。采集数据与玩家正式成绩隔离。离线复核要求正常退出、固定包清单和启动前后散列一致，0.1.16 起还需记录 `profile=test`。用手机高速摄影另验操作响应。

同框摄影前先确认车尾下方能看到橙色转向条。简易场选择「06 试车场」，「07 双轴练习」没有赛车。0.1.24 至 0.1.27 进入「01 回声公路」后按 F2 或 fn+F2 调出转向条。0.1.28 起使用上述手动采集参数时默认显示。画面内应同时拍到手、转向条和车身，避开连接码。

`sports.py` 中 `phone.changes` 和旧字段 `highest_observed_phone_switches_in_one_session` 统计运动项目变化。`continuous_input_switches` 只累计同一连接上解除控制后更换输入方式的次数，重新采集或换连接会重新计数。逐条查 `mode_edges` 里的接收间隔、缺号和锁定状态，并对照游戏恢复时第一步的 `resume_checks`。`phone_transport_steps` 按事件记录的 native、web、unknown 分组，触控本身无法证明走的是哪种连接。以上计数均不证明真机、持续时间或回正后每段都有实际操作。

## 独立包示例（未运行，0.1.8）

```sh
python3 Tests/QA/metal.py run --app Builds/0.1.8/ALTITUDE.app --path rally --quality native --loops 4 --out Evidence/QA/rally-a
python3 Tests/QA/metal.py run --launchservices --app Builds/0.1.8/ALTITUDE.app --path rally --loops 1 --out Evidence/QA/rally-foreground
python3 Tests/QA/metal.py run --launchservices --app Builds/0.1.8/ALTITUDE.app --path rally --pace swap2 --loops 4 --out Evidence/QA/rally-swap2
python3 Tests/QA/crosscheck.py Evidence/QA/rally-swap2
python3 Tests/QA/metal.py run --app Builds/0.1.8/ALTITUDE.app --path manual --quality native --fullscreen --out Evidence/QA/phone-manual
python3 Tests/QA/metal.py report --out Evidence/QA/rally-a
```

- `rally`、`bike-tour`、`plane-tour` 分别首跑一次、复跑三次。A 档 `native`，B 档 `scaled`，均请求 1920 × 1080。C 档加 `--fullscreen`，不强制窗口尺寸，另查内屏是否真正全屏。复跑前核对各目录 `capture.json` 的 `app_sha256`、显示、画质和电源。手动模式只加输出、画质和显示参数，正常退出游戏后再分析。
- `summary.json` 按 `phase=play` 分段，首复跑单列。退出码 0 表示所查数据过线，1 未过线，2 证据不全，3 需人工复查。单次结果仅覆盖该路径和该环境，不能替代稳定性、画面、真机延迟和其他路径测试。重新分析原始记录会另写 `*-review-N`，原报告保留。
- 默认直接启动。先按 PID 启动监听，再用相同 PID 进入游戏。`startup` 从放行独立应用开始，分开报告首次观察到的 Metal 上屏、首条帧日志和首次取得控制的耗时。启动画面可能是片头，磁盘与着色器缓存状态未知。
- 若默认启动未获得可见窗口，可加 `--launchservices` 通过 macOS 正常新开一份应用。它只监听启动回调给出的本次进程 PID，等待这个进程退出。计时从启动请求开始，附加监听可能遗漏冷启动首帧，报告一定保留此警告。比赛阶段仍要求全程逐帧覆盖。两种启动方式要分组，不能混作同一轮成绩。
- `--pace software`、`--pace swap1`、`--pace swap2` 分别传递同名的 `-altPace` 值。省略时保持游戏默认值。使用 0.1.3 或更新支持此参数的版本，核查 `events.tsv` 的 `pace` 行。开启两次垂直同步前核对目标屏幕刷新率。
- `one_plus_three_complete` 只表示四个分段的证据齐备。自动测试须按顺序记录第 1–4 局，实际运动须与请求一致，每段都须进入结算。首局与其余三局同在一个进程内，`previous_exit_to_control_ms` 单列上局结束到下局受控之间的间隔。有一次门槛未过就不能按四局平均数宣布通过。
- `presented.csv` 保存逐帧 Metal 上屏区间及最近一帧游戏数据。FPS 用间隔数除以总秒数。P95、P99 按升序排名向上取整，门槛 58 FPS、18.5 ms、33.5 ms。首尾跨界卡顿整段保留。每次 ≥50 ms 停顿均列出，距离相差 ≤10 米的记录仅提示回看，确认同位置复现后判失败。`engine_only` 只供定位。
- `memory.csv` 约每秒采一次目标进程 `ri_phys_footprint` 和 RSS。持续跨度满 30 分钟给出首尾各 5 分钟及逐分钟内存中位数，另核对路线、实际受控时长、手机状态与趋势。显示数据是当前模式和允许的刷新范围，不能代表每一瞬间的面板刷新率。

## 数据来源与边界

仅对新启动的游戏子进程设置 `METAL_PERFORMANCE_PER_FRAME_SIGNPOSTS=1`。按 PID 过滤系统 `com.apple.FramePacing` 的 `OnGlassDrawableInterval`，读取包含首尾的 Mach tick，用本机取回的时间基换算。保留 `events.ndjson.gz`。对齐时使用事件所属时钟和游戏 Unix 毫秒，位置是估计值，不可当作手到画面延迟。系统事件格式可能变化，换系统须先跑探针。出现断档、多图层歧义或覆盖不足时标记证据不全。

若事件的结束 tick 加一恰好等于起点，系统会在总数中包含这个零时长事件。报告保留其标识，FPS 和分位数只使用正时长区间。可用 `probe --no-vsync` 在探针自己的 Metal 层上禁用垂直同步，核对 `Detached=1` 与实际呈现回调。`crosscheck.py` 按同一 PID 复核系统各窗口内的原始数量、总时长、最大值和最小值，并列出与失焦等事件相近的卡顿。即使系统汇总漏掉卡顿，原始成绩也保留该帧。跨休眠后时钟基准可能不同，须另查汇总差异。

`metalperftrace listen` 也按 PID 限定，`metal.jsonstream` 中显式像素值用于核对渲染层尺寸，其秒级汇总不能推出逐帧分位数。游戏实际内部尺寸来自 `frames.csv` 的 `internal_w,internal_h`，输出尺寸可用 `output_w,output_h` 交叉检查。未启用全局跟踪，未更改权限、系统设置或别的应用。监测工具本身有运行开销。Apple [Metal 时间定义](https://developer.apple.com/documentation/metal/mtldrawable/presentedtime) 与 [性能采集介绍](https://developer.apple.com/videos/play/wwdc2026/388/) 可供复核。
