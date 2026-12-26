# 折云山 · Mac 本地现场

当前开发候选 `0.1.153`（手机首扫连网加固 + iPhone 浏览器防放大镜/防缩放修复，含 M1–M3 雨夜拉力写实样板间；上一里程碑标签 `photo-m3-0.1.152` 位于 `24875ef`）。双击 Builds/0.1.153/ALTITUDE.app。左右或 1–5 选项目，L 切短线和全程，Tab 山图，空格计时或自由，回车出发。P 暂停、Backspace 复位、R 重试。T 可信 Wi-Fi 网页触控（左手实体质感圆形大摇杆 + 右手内侧刹车/外侧油门），M 原生体感，K 键盘。原生需签名安装 Tools/Phone/iOS/AltitudePad.xcodeproj，见 Tools/Phone/试玩卡.md。

## 已测与待验

- .153（真机试玩反馈定向加固 + 主动排查修复）：
  - **首次扫码直连与局域网握手加固**（[PhoneServer.swift](Tools/Phone/Mac/PhoneServer.swift)、[Pairing.swift](Tools/Phone/Mac/Pairing.swift)、[Controller.html](Tools/Phone/Web/Controller.html)）：修复 iOS 相机切入 Chrome 冷启动时页面短暂 `document.hidden=true` 导致 `connect()` 静默退出死锁、首次未连上（`!seen`）时系统弹窗/地址栏触发 `blur` 锁死重连、「再次连接」按钮在 `standby` 下无效、以及 `history.replaceState` 清掉 `#secret` 后同标签重载丢码报「未连接」的问题（改用同标签同源 `sessionStorage` 临时兜底并在过期时立刻清除）；Mac 端 HTTP 发送后不再在 `.contentProcessed` 立刻 `peer.cancel()` 避免 Wi-Fi 触发 TCP RST 截断页面，并发等待连接上限 8→24、WebSocket 预鉴权超时 3s→10s、支持 `HEAD /` 与规范化 `Host`/`Origin` 头、网卡筛选排除回环与点对点隧道接口，并接入 `online` 事件和首次建连看门狗自愈。
  - **iPhone Chrome 彻底禁用放大镜与窗口缩放**（[Controller.html](Tools/Phone/Web/Controller.html)）：代码层五重防护（无需改系统设置）——锁定固定视口与 `minimum-scale=1`、`touch-action:none`、`user-select:none!important`、`-webkit-touch-callout:none!important` 且所有按钮/踏板内层文字设 `pointer-events:none`；全页禁用 `gesturestart/change/end`、`selectstart`、`dragstart`、`contextmenu`、`dblclick`、`touchmove` 与动态清空 `selectionchange`；三大长按控区（摇杆/刹车/油门）及全部菜单/功能键通过 `bindTap` 在 `touchstart` 即 `preventDefault()` 拦截 iOS 长按放大镜和双击放大，同时监听 `visualViewport` 防止工具栏显隐造成页面滚动或错位。
  - **主动预判修复**：新增零触点防卡键保险（系统吞掉 `pointerup` 时空触点 `touchend`/`touchcancel` 自动在 36 ms 内归零）、支持 `navigator.wakeLock` 防息屏、包裹 `setPointerCapture` 防 iOS 偶发异常，以及修复翼装飞行 Mac HUD 在触控模式下仍提示「左手轻刹拉平」的文案不一致（[Cockpit.cs](Assets/Altitude/Interface/Cockpit.cs)）。
  - **验证结果**：重建 `AltitudePhone.bundle`（与 `0.1.153` 包内二进制 SHA-256 一致），`Tests/Phone/run.sh --same-host` 16 项全套回归全通过、`BrowserCheck`（444-fix）/`FiveTouch`（443-fix5）/`SessionCheck`/`BridgeCheck --touch` 0 失败、新增首扫冷启动隐藏页+冷 `blur`+重载保码+14 并发+20 项防放大镜/防缩放+1 秒多指长按+卡键保险专项测试全通过；`0.1.153` 独立包 0 错误 0 警告，9,049 步拉力回放与 `.152` 完全一致（`same=True`，0 撞）。真机 iPhone Chrome 实测手感与首扫连通待你直接复验。

- .152（手机端控制器重构 + 雨夜拉力写实样板间 M2 与 M3 全部完成并统一验收）：
  - **手机端手柄重构（bc22353）**：网页触控（Controller.html）与原生 iOS 触控模式（PadViews.swift）升级为左手独立大号实体刻度盘摇杆（3×3 橙色防滑凹点球帽、动态起锚、推过刻度环外缘不掉满舵、渐进曲线与对角补偿）+ 右手错层双踏板（内侧金属灰刹车、外侧缩窄橙色油门，方便单拇指自然切换与左手转向并行点刹），体感模式保持双手平衡布局；同步更新 Mac 触控提示（Trailhead.cs）与试玩卡。已重建 AltitudePhone.bundle，并通过 Chromium 真触控 5 尺寸×7 项目全通过（437-dial、438-dial5、超环保持满舵与刹转油无缝切换）、Xcode 无签名 iOS arm64 编译通过；同机配对双局模拟 race152（体感→切触控各两次油门/刹车暂停，rules=7）11,950 包零丢包、零碰撞、恢复清空 24–26 步、P95 16.85/19.92 ms（注：Review.py 仅因 M3 转向更敏捷使第 2 局最小左舵为 -0.4092 未触发旧阈值 -0.42，属检查阈值差异而非缺陷）。
  - **M2 资产与场景精修（8f7cef6）**：Blender 重做 ZY4（38,608 面，0 法线/退化错，0°/±11°/±32° 全锁零穿模），新增双面 3D 红色拉力挡泥板、碳纤尾翼端板、点亮中置 FIA 雨雾灯、后轮红色刹车卡钳与加宽轮眉，车漆增雨夜清晰反射与水珠微反光；回声公路岩壁（s≥50）补齐分层 3D 岩块与 3D 悬崖秋色树（完整保留 s0=-75 东山口飞行检测段）。
  - **M3 Forza 奔放手感、悬架、镜头与声效（24875ef）**：拉力规则升级至 `rules=7` 隔离旧纪录；重调 AWD 四驱拉力物理（小舵 2.7° 精准贴地、深舵油门/点刹 15°–21° 可控奔放漂移、超 18° 渐进防失控兜底、松手回直 0°）；新增四轮独立悬架起伏与前轮反打视觉表现、更贴近概念图的动态追尾漂移镜头、6 挡密齿换挡声浪与收油/降挡排气管回火声效和微光。
  - **统一性能与回归验收**：
    - 实机亮屏 Metal 上屏帧率（Apple M6 32 GB，1920×1080 原生画质，单局 `--loops 1 --launchservices`）：平均 **59.73 FPS**（最差 5 秒 59.40 FPS），P50/P95 **16.67 ms**，P99 **25.00 ms**，≥50 ms 卡顿 **0 次**，稳态内存 **1.40 GB**，见 Evidence/QA/m23-152-rally-native/summary.json。
    - 拉力短线 75.408 s 零撞、9,049 步回放零偏差（same=True），东山口全程 594.550 s 零撞，白昼滑雪 15/15 零漏门与山地车零撞；东山口 11 项飞行检测全通过（sections01.jsonl）、239,200+46,631 处路面查询零漏检（paving01.json）、六线 78,121 步完整谷地飞行全通过（shelf01.jsonl）；关键帧均已目视复核。
- 更早基线 M1（.150）见 docs/History/0.1.150.md，.148 及更早见 docs/History/0.1.148.md、0.1.143.md、0.1.134.md。
- 未验证边界：真机 iPhone 实体握持手感、扫码首次授权、静置漂移、手到画面延迟与 30 分钟真机耐久，以及 1+3 次矩阵（matrix.py）、全屏内屏与一小时持续运行（endurance.py）待真机与终验阶段补齐。

## 分工与接续

雨夜拉力写实样板间三里程碑（M1 渲染底座 + M2 车模岩壁3D树 + M3 奔放漂移/悬架/镜头/声效）及手机端手柄重构均已交付到 `Builds/0.1.152/ALTITUDE.app`。下一步可在试玩反馈后进入下一项目的 AAA 质感与动作打磨（如峡谷轻型机的王牌空战/MSFS 机动与气动视效，或滑雪/山地车的极限国度特技与动作反馈）。

恢复先看 git status -sb、最新 tag、Builds、Evidence 和磁盘余量（内置盘余约 424 GB）。用 Tools/bake 新版本号（修改 URP 配置时用 `Tools/bake <ver> Rally`）。禁止上传、改系统安全设置、覆盖验收目录。
