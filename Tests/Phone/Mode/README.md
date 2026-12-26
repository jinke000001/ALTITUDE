# 折云山手柄 · 同次配对切换

[首次扫码与拒绝权限后的恢复](Onboarding/README.md) 记录 11b 隔离候选。

[短线与全程的兼容、恢复及回归入口](Length/README.md) 记录 05 至 10。以下保留 01 至 04 的验收基线。

## 已合入的版本与恢复入口

**01 至 04 均已合入，现有主线无需重复打补丁。** 从 [试玩卡](../../../Tools/Phone/试玩卡.md) 开始。首次使用体感请先看 [手柄安装说明](安装手柄.md)。最新版手柄可在同一次 M 配对里切换体感与触控。T 是独立的网页触控方式。

|用途|固定源|本地核对|
|---|---|---|
|Mac 0.1.31|构建 `27842d602eaa508376e52145432cc3f2dfc6c13d`，连接文案 `916012c`|包清单 `47056630`，托管 DLL `491e5464`，插件 `8dee11f7`|
|Mac 0.1.28|`d9197f7584a49c3f1de3fa42fb519687065d9685`|`Builds/0.1.28/ALTITUDE.app`、`Evidence/0.1.28/app.sha256`|
|新版 iOS 手柄|`7f7dc9d3d0eb23b67cfa7b2f1005335b433b8426`|`AltitudePadApp.swift` 为 `325b251ada316e0f09b8d6ee5762119f1bdfb2cc2db8879e11d51bd86a09e9e9`|
|本机 QA 副本 028a|主程从 0.1.28 实测，托管 DLL 保持原样|`.work/Phone/player-028a/pinned.json`、`Evidence/Phone/player-028a-synthetic/`|

只需恢复手柄工具时，在根目录导出到全新隔离目录。以下命令不替换主线或正式包，也不启动游戏。若要复验 03 修复之前的手柄，单独导出 `d9197f7`。新版手柄的 Xcode 工程位于导出目录下 `Tools/Phone/iOS/AltitudePad.xcodeproj`。

```sh
set -eo pipefail
mkdir -p .work/Phone
stage=$(mktemp -d .work/Phone/recovery.XXXXXXXX)
git archive 7f7dc9d Tools/Phone | tar -xf - -C "$stage"
"$stage/Tools/Phone/build-ios.sh" Release
python3 -B Tests/Phone/AppCheck.py --app Builds/0.1.28/ALTITUDE.app --revision d9197f7
```

03 的 iOS 无签名构建证据见 `Evidence/Phone/200-ios-guard.log`。`198-early.log` 用 `d9197f7` 旧源码复现 8 处失败，`199-early.log` 用候选重测，`202-model-release.log` 在合入后按真实代码再次复测。028a 的触发条件、签名前后和原包清单核对见 `193-helper.log`、`194-assemble.log`，独立复核见 `Evidence/QA/air-01/63-pad-package.log` 和 `64-pad-text.log`。`201-review.log` 核对 2,883 个物理步及 5,364 行回放。028a 仅在 `.work/Phone`，使用无网络、无二维码的模拟插件，不能作为正式包交付。

## 保留的补丁与回退证据

原始基线是 `97e66c7`。仅用于与旧版逐步比较或在隔离目录复核。正式首轮三包由 `206fb2c` 合入，随后 `d9197f7` 记录实际手柄传输方式。

仅在匹配上述基线的副本操作，主程先退出 Unity。补丁只覆盖表中指定文件，完整的修改前、修改后 SHA-256 和路径逐项列在同名 `.sha256` 中。02 包复用动作 7 和 2。03 只更新 iOS，解决切到触控后旧动作提醒锁住回正的问题。应用顺序如下。

|补丁|SHA-256|范围|
|---|---|---|
|01-dual.patch|247340439816fdcfad692c6e3cefe8e14f2c5f9c5b8c9455456dcb9bc4ad4c50|3 个 Mac Swift 文件、3 个 iOS Swift 文件、PhoneLink.cs|
|01-observe.patch|c78daf1f5a6c8f2b2ccc459d11bf6cc8a7c669aa07c3717966b830d9041b5af1|离线统计、Swift 回放及包检查器|
|02-relay.patch|cf8a83eedb0d1ff8fc9a6d2b4bd3ccc37a466f999d39bfd4fd17d047a287b3fc|InputGate.swift、PadViews.swift、Controller.html|
|03-ios-guard.patch|0e30a60b3bcbb00c9c80ee8347473158428a54b907705d18deecea27701f1d80|只改 AltitudePadApp.swift，按每次传感器启动区分回调|
|04-recovery-copy.patch|3d4c6375fff42c4796c8c0b4af3e9f97f284d7122c1d548732d059e931050cc0|另以 `6b05fb9` 为起点的六个 C# 文件，区分等待连接、重连未回正、已回正待继续|

下面两个循环只适用 01 至 03。04 使用独立基线，见本文末尾。重新导出 03 的无签名 iOS 工程见 `Evidence/Phone/203-restore.log`，01 至 03 的 11 份源文件逐一还原见 `204-pins.log`。

```sh
set -e
for p in 01-dual 01-observe 02-relay 03-ios-guard
do
  awk 'NR>1 {print $1 "  " $3}' Tests/Phone/Mode/$p.sha256 | shasum -a 256 -c
  git apply --check Tests/Phone/Mode/$p.patch
  git apply Tests/Phone/Mode/$p.patch
  awk 'NR>1 {print $2 "  " $3}' Tests/Phone/Mode/$p.sha256 | shasum -a 256 -c
done
Tools/Phone/build-mac.sh install
Tools/Phone/build-ios.sh Release
```

已整合的工作区不必再次应用。每一步分别核对，两个 Swift 文件在 02 包再次变动，手柄入口在 03 再次变动。Mac 安装脚本保留原 `.meta` 和对应 `.work/Phone/mac.*/previous-AltitudePhone.bundle`。原插件可执行文件的 SHA-256 为 `57834966d64cdbe4a3d75c255b073a536c550072933ea0169b3500436a23e955`。iPhone 用 `Tools/Phone/iOS/AltitudePad.xcodeproj`，无签名产物位于 `.work/Phone/iOS/Build/Products/Release-iphoneos/AltitudePad.app`，不能直接装机。Unity 应从匹配的 C#、资源和插件重新导出 Mac 包，保留既有验收版。02 版手柄与 01 版 Mac 候选混用时，新增的山图和接力按键可能无效，两者共用同一能力标记。

仅在所有补丁已应用且后续没有改动目标文件时逆序回退。单独更新或撤销 03 时，只需重新构建手柄。检查失败应保留现状确认差异。若只应用了部分补丁，则只撤销已应用的部分。

```sh
set -e
for p in 03-ios-guard 02-relay 01-observe 01-dual
do
  awk 'NR>1 {print $2 "  " $3}' Tests/Phone/Mode/$p.sha256 | shasum -a 256 -c
  git apply --reverse --check Tests/Phone/Mode/$p.patch
  git apply --reverse Tests/Phone/Mode/$p.patch
  awk 'NR>1 {print $1 "  " $3}' Tests/Phone/Mode/$p.sha256 | shasum -a 256 -c
done
Tools/Phone/build-mac.sh install
Tools/Phone/build-ios.sh Release
```

在隔离副本逐个应用、回退 01 和 02，11 个文件还原逐字节一致，见 `Evidence/Phone/185-edge.log`。Mac 插件路径为 `Assets/Altitude/Phone/Plugins/AltitudePhone.bundle/Contents/MacOS/AltitudePhone`。固定 02 的 SHA-256 为 `8dee11f7bd2f4e369d438802bc177f5642d5de189caa640769ed099c81356d16`，隔离 iOS 无签名构建的可执行文件为 `40cc355bf1a90ede4b7edfada16bd074a63a198fbfd7ab45317911cabd613946`，见 `179-build-relay.log`。构建后要核对实际散列，打包签名可能改变二进制。

## 关联代码与证据口径

- 0.1.28 版本在 `Assets/Altitude/Core/Trailhead.cs` 的 `AcceptInput` 处理菜单 `menu` 开关山图，且仅在滑雪结算 `next` 转选山地车。`Assets/Altitude/Core/AltitudeGame.cs` 的 `controller` 事件同时记 `transport={phone.Transport}` 和 `motion={phone.Motion}`。状态去重键要含传输方式，不能只靠 motion 标志。
- `phone.csv` 每行的 `motion` 表示当前输入，1 体感、0 触控。`axes.csv` 的 `source` 表示游戏实际应用的来源。`events.tsv` 的 `transport` 才区分原生加密 `native`、网页 `web`、未监听 `none`。原生触控为 `native` 和 `motion=False`。没有传输记录时单凭触控数据不能认定使用哪个客户端。
- 在菜单、暂停、结算可切换。此时旧动作作废，四轴归零，需松手回正并主动继续。比赛和倒计时不允许换源。旧客户端、未知版本、旧桥接层、旧主机均保留原操作能力，隐藏新功能。在 Mac 按 T 或重新按 M 会开启全新配对。
- 一个配对内不同输入源各有独立的采样时钟。`--allow-switch` 在切换边界单列 Mac 接收时间差、缺号、两侧锁定状态，禁止跨源相减传感器时间。菜单切运动和切输入源单独记。真实验收只认同版独立包、同设置、同一台 iPhone 的实测。

## 复验

合入后可在根目录直接使用 `--project` 读取当前代码与插件。默认无该参数读取原隔离候选。`--same-host` 才在私网接口开临时端口，同一台 Mac 自己连接，不接真机，连接图案仅在进程内传递，不存盘。每次替换为未用过的证据编号。

```sh
python3 -B Tests/Phone/Mode/EdgeCheck.py --project
python3 -B Tests/Phone/Mode/Menu.py --project --relay
python3 -B Tests/Phone/Mode/Web.py --project --relay --same-host --compact
python3 -B Tests/Phone/Mode/Handoff.py --project --same-host localA --mode matrix --seconds 120
python3 -B Tests/Phone/Mode/Audit.py Evidence/Phone/localA-mode-synthetic/both/phone.csv --seconds 120
python3 -B Tools/Phone/analyze.py Evidence/Phone/localA-mode-synthetic/both/phone.csv --source simulation --allow-switch
Tests/Phone/Replay.sh Evidence/Phone/localA-mode-synthetic/both/phone.csv
```

`matrix` 的兼容组使用固定提交 `d0a15dd` 和 `Builds/0.1.21/ALTITUDE.app` 的旧插件，仅调用其中插件，游戏不启动。缺旧包时可用 `--mode both` 只测新组合。`--seconds 1800` 在 11 段持续有效操作之间额外插入 10 次暂停换源，实际耗时稍长。树中证据均为同机仿真。保留 `163` 首次发现的回正时序失配，修正后 `167` 和 `174` 通过。`182` 新候选 8,602 行全部回放相等，缺序两处在回正与换源边界。`184` 首次测试误把空统计视作字典，`185` 复验已修正。`186` 和 `190` 为 macOS WebKit 的 568×260、844×390 视口。`181` 为 SwiftUI 视图渲染。均非手机拍摄。

## 0.1.28 回归

以下入口只调用固定 Mac 包里的 `Assembly-CSharp.dll` 和 `AltitudePhone.bundle`。保留真实桥接和 Swift 触控计时器，以内存纹理和传感器样本代替手机，游戏不启动。记录的每条旧重试先确认进入接收队列，再确认未被下一来源或下一项目消费。三次显式挂起都应清空输入，重连后先锁定，重新校准并继续后仍在原生触控。手柄停止提交体感时，触控回切体感不能靠历史姿态通过校准。

```sh
python3 -B Tests/Phone/Mode/Recovery.py --app Builds/0.1.28/ALTITUDE.app --revision d9197f7 --same-host localB
python3 -B Tests/Phone/Mode/Review.py Evidence/Phone/localB-recovery-synthetic
python3 -B Tests/Phone/Mode/Model.py
```

- 正式包 196 同机录制 728 行，三次模拟挂起各 5 ms 观测到四轴中立。刻意停用传感器后，从触控切回体感的接收间隔有一次 102.566 ms，仍锁定等待真实新样本。`Review.py` 另能核对只在本机保留的 `player-028a-synthetic`。该次游戏由主程操作隔离副本，真实 Unity 和同一份托管 DLL 配无网络测试插件，五个运动各 3 段共 2,883 个物理步，10 次输入切换与 1 次计划中断，故未在同一条连接内连续换源 10 次。
- 03 前用 `Model.py --before` 可重现原生启动后两秒内切到触控的旧警告。只使用从源码提取的 ControllerModel、Dispatch 定时器和假设备，不调用系统动作、相机或局域网权限。8 个并发场景的 8 处失败见 `198-early.log`，修复版见 `199-early.log` 和 `200-ios-guard.log`。iOS 设备签名、装机、实际触摸和相机扫码仍未验收。

## 0.1.31 回归与 04 复原

04 处理重连后仍提示等待手机、触控恢复却提示横握、回正后看不出如何继续的问题。原图 `Evidence/Phone/player-028a-synthetic/ui-002-lost.png` 的第 714 帧距日志中的重连仅一帧。旧版标签模型在 1,438 项中未通过 661 项，见 `207-old-ui.log`。候选、合入版、独立 QA 的标签重测分别见 `208-copy.log`、`210-ui-integrated.log` 和 `Evidence/QA/air-01/81-screen-a.log`。这些测试只取实际 C# 绘制的文字，不能判断像素、重叠或可读性。

在工程根目录运行以下命令，选择固定的 0.1.31 源码和包，既不启动 Player，也不开监听。固定 DLL 的双输入菜单 27,508 条、失联与过早踩踏回归 31,011 条、标签 1,438 条均通过，见 `213-app-offline.log`。首次 `211` 的菜单测试入口拒绝了包参数，现须同时指定 `--project --app --revision`。旧版失败可用 `Screen.py --before` 重现。

```sh
set -e
app=Builds/0.1.31/ALTITUDE.app
rev=27842d6
python3 -B Tests/Phone/AppCheck.py --app "$app" --revision "$rev"
python3 -B Tests/Phone/Mode/Screen.py --revision "$rev"
python3 -B Tests/Phone/Mode/Menu.py --project --relay --app "$app" --revision "$rev"
python3 -B Tests/Phone/Offline/OfflineMenu.py --app "$app" --revision "$rev" --early-pedal
```

04 原版与候选的完整散列在 `04-recovery-copy.sha256`。只在临时副本重放下列操作。首次 `212` 在父 Git 仓库的子目录里发现补丁未应用。以下方法隔离父仓库后，逐字节还原六个文件，并核对 916012c 与 27842d6 上的结果一致，见 `214-04-restore.log`。

```sh
set -eo pipefail
mkdir -p .work/Phone
p="$PWD/Tests/Phone/Mode/04-recovery-copy"
stage=$(mktemp -d "$PWD/.work/Phone/recover04.XXXXXXXX")
awk 'NR>1 {print $3}' "$p.sha256" | xargs git archive 6b05fb9 | tar -xf - -C "$stage"
(
  export GIT_CEILING_DIRECTORIES="$PWD/.work/Phone"
  cd "$stage"
  if git rev-parse --show-toplevel >/dev/null 2>&1; then exit 1; fi
  awk 'NR>1 {print $1 "  " $3}' "$p.sha256" | shasum -a 256 -c
  git apply --check "$p.patch"
  git apply "$p.patch"
  awk 'NR>1 {print $2 "  " $3}' "$p.sha256" | shasum -a 256 -c
  git apply --reverse --check "$p.patch"
  git apply --reverse "$p.patch"
  awk 'NR>1 {print $1 "  " $3}' "$p.sha256" | shasum -a 256 -c
)
```

### 对照恢复时的实际画面

仅对主程触发过的隔离测试包，从本机记录中找出断开、触控重连、仍等回正的那张画面。先验两套构建清单，关联当时的控制器、物理步和截帧事件，再人工核对呈现的文字。工具要求测试插件无二维码，不读取或采集普通用户屏幕。原版此时错误提示「等待手机」与「横握」。新版本应提示「等待回正」和「松开手指」，再回正并手动继续。

```sh
python3 -B Tests/Phone/Mode/Review.py Evidence/Phone/player-028a-synthetic --ui
```

仅日志与截图的配对检查见 `220-ui-match.log`，命中旧版第 714 帧。六个错配样本均被拒绝。单凭日志不能宣称界面已正确显示。

### 同次配对半小时

191 使用 `d9197f7` 的 PhoneLink（`83a36e17`）、Mac 插件（`8dee11f7`）和 Swift MotionSession（`ff3bc3b2`）。这是同一台 Mac 上的合成姿态与触屏事件，未启动游戏，未调用 iPhone。执行和复算日志分别在 `191-integrated.log`、`191-mode-synthetic/both/run.log` 和 `221-191-review.log`。原始 CSV 的 SHA-256 为 `3cafd3c4ecbefbda6d8d89a516275ef7470823f2fad89b11d5f24c176225fb79`。

- 主测试持续 1,808.605 秒，一条原生连接，十次换源，十一次主动回正后继续，138,011 条输入逐行回放一致。单独的触控挂起在停止录制后注入，5 ms 观测到四轴归零，随后重连并重新回正。
- 每段取最先收到的 120 秒持续加速、连续反打原始样本。最差接收间隔 P95 为体感 16.915 ms、触控 19.629 ms，未发现超过 100 ms 的间隔。第 88,745 行恢复进入比赛时序号跳过一个，相隔 22.501 ms，前后均为四轴零。此处记录现象，不能据此判断网络丢包。
- `Audit.py` 将每种来源和边界分别统计，多个来源间不会对传感器时间作差。历史三组与六个异常反例见 `217-previous.log` 和 `218-guard.log`。不能用本机接收间隔替代真机同框响应测量。

### 固定包的模拟回归

`222-app-recovery.log` 调用 0.1.31 包内实际 DLL、插件及同版本 Swift 源码，只与本机临时端口通信，不启动游戏。四组输入通过，三份回放分别为 192、118、798 行，九次故障注入在 365 ms 内观察到中立。另一次恢复测试的 729 行全部回放一致，三次触控挂起均在 5 ms 观察到清零，重连后都要求回正和主动继续。切换与段内各缺一个序号，最大跨源间隔 80.2203 ms。等待重连所需的时间与输入清零时间分别计算。以下复测会占用一次临时局域网监听，需替换为未用过的编号。

```sh
set -e
app=Builds/0.1.31/ALTITUDE.app
rev=27842d6
python3 -B Tests/Phone/AppCheck.py --app "$app" --revision "$rev" --same-host localC
python3 -B Tests/Phone/Mode/Recovery.py --app "$app" --revision "$rev" --same-host localD
python3 -B Tests/Phone/Mode/Review.py Evidence/Phone/localD-recovery-synthetic
```

### 同机切换复核

在工程根目录用 `python3 -B Tests/Phone/Mode/StressAudit.py` 可复跑同机 dz115a 的 1 个原样和 6 个内存注入用例。原始文件只读。证据在 Evidence/Phone/411、412、413、414、415 开头的日志。412 中的旧版本会接受运动中缺号、暂停残值和双端超时。

`Audit.py` 用退出码 2 表示无效或动作不合格，用 3 表示局内缺号、超过 100 ms 的采样间断，或连续两分钟体感段接收 P95 超过 35 ms，需要单独复查。通过仅指本机合成轨迹的结构和这些指标。屏幕、回正或输入切换边界处的单个缺号只作记录，日志不能证明其成因。本检查不包含手机授权、无线传输、实拍转向或画面呈现。
