# 手柄的短线与全程

在路线菜单或山图点手机的「短线 / 全程」。手机和 Mac 均支持路线回报时，等手机显示新的起终点再「松手回正」并出发。旧版看 Mac 确认。两个练习项目没有路线选择。「计时 / 自由」独立。

|版本|作用|隔离恢复记录|
|---|---|---|
|05，已进 0.1.33|动作 11，开启前由游戏指定支持哪些运动。原有按钮编号不变，10 仍为挂起。|236，另见 QA 复核|
|06，已进 0.1.35|保护等待读取的路线选择。读取后至少一帧及新心跳才能再次回正，允许同连接立即切换控制方式。|267，原版延迟复现 265，修复后 266、289|
|07，以 0.1.35 为底|为翼装单独协商第 5 位。旧手柄和旧插件保留低 4 位。旧托管桥接不认识大于 15 的值，因此项目开启第 5 位时须同时更新 C#。|285，连接对照 271 至 278、290|
|08，接在 07 后|只修改 iOS 和网页菜单的「看 Mac 确认线路」。|300，截图 294 至 296|
|09，已在工程接入|原生与网页显示 Mac 确认的短线、全程和目的地。只有双方都支持时，每个原心跳追加两字节。|314、315，兼容 317 至 323，回归 324 至 340|
|10，接在 09 后|网页与原生菜单补山地车和轻型机里程。翼装短线显示「双石门」，全程显示「双岸归航」，均不显示距离。|342 至 348，359 至 362|

每个补丁的同名 .sha256 按修改前、修改后、工程路径排列。恢复时在全新副本按顺序应用，撤销时反向逐份核对，重新编译对应的 Mac 插件和 iOS 工程。正式包保持原样。编号指 Evidence/Phone 下的同机仿真，不含 iPhone 实测。

## 复验入口

从 ALTITUDE 工程根目录执行。以下操作不会启动 Unity、Player 或手机监听。固定包的菜单测试使用原版 DLL、同版游戏逻辑、内存纹理及模拟输入。0.1.35 额外指定 --activation-key 可复现用 Return 激活窗口时直接继续的问题。首帧保护从 547427e 起可验证。

~~~sh
s=Tests/Phone/Mode/Length
app=Builds/0.1.35/ALTITUDE.app
python3 -B "$s/Check.py" --revision d0d86c3
python3 -B "$s/MenuCheck.py" --app "$app" --revision d0d86c3
python3 -B "$s/MenuCheck.py" --activation-key --revision 547427e
~~~

带 --same-host 的命令将按顺序使用本机私网地址上的临时服务。同一台 Mac 连接自己，测试进程仅在内存接收本次专用邀请。系列名须未使用。网页截图只在配对完成、邀请失效且地址片段清空后生成。原生截图使用相同的 SwiftUI 组件在 Mac 渲染。

~~~sh
python3 -B "$s/Wire.py" --app "$app" --revision d0d86c3 --mask 1 --delayed --same-host localD
python3 -B "$s/Panels.py" native --app "$app" --revision d0d86c3 --mask 1 --series localN
python3 -B "$s/Panels.py" web --app "$app" --revision d0d86c3 --mask 1 --compact --same-host --series localW
~~~

07 联调可用 --mask 31，单测翼装延迟可加 --delayed --delay-route 4。--case four-client、four-host、four-bridge 依次混入 0.1.34 的手机、Mac 插件、C#。组件测试人为指定可选项目，不证明实际游戏已实装相应运动的长线。

## 手机上的已选路线

09 在游戏的 Change 内调用 `phone.SetState(Phase,sport,Full)`。菜单首次显示便要调用，确保扫码时已能确认选中路线。继续使用二参接口的旧游戏保留原心跳和操作，手机不会自行猜测切换结果。游戏仍决定 RouteMask 的可选范围。开启第 5 项时，游戏的 fullLength 数组也须能表示项目 4。

手柄按钮、键盘或存档选择了路线后，由游戏确认选择。协商成功时，运动菜单的 1 和 2 分别代表短线、全程，练习场为 0。旧端不追加字段。选项不可用时仍显示短线和目的地，不显示切换按钮。按原有动作 11 选线后清除校准，玩家重新回正。输入采样及上传格式不变。

以下是合入 09 并重编后的复测方法。把 `--app <固定应用> --revision <对应提交>` 加到 MenuCheck、Wire 或 Panels 时，可指定固定包。未提供这对参数时使用当前工程。Series 标记要换成新的。

~~~sh
s=Tests/Phone/Mode/Length
python3 -B "$s/Check.py"
python3 -B "$s/MenuCheck.py" --activation-key
python3 -B "$s/Panels.py" native --mask 31 --confirmed --series routeN
python3 -B "$s/Panels.py" web --mask 31 --confirmed --compact --same-host --series routeW
python3 -B "$s/Wire.py" --mask 31 --confirmed report --same-host routeA
python3 -B "$s/Wire.py" --mask 31 --confirmed legacy-call --same-host routeB
~~~

09 的隔离记录包含 86,016 个协商状态，36,002 组同一合成输入下的轴、标志及按键对照。317 至 322 为同机 6 组，每种输入保持转向与油门约 3.5 秒，见 323。327 至 334 使用复测入口覆盖掩码 0、3、31 及旧接口。339 和 340 使用已合入的工程源码与 Mac 插件，核对掩码 11、42,156 条离线断言和 42 次同机状态。合成重力与触控只能检验传输、状态和布局，真机传感器及时性仍须实测。

### 路线文字复验

10 只更新网页和原生界面，Mac 插件内含网页，仍需重新编译 Mac 与 iOS。带 `--confirmed` 的两条 Panels 命令加上 `--labels`，核对五项两线的名称、起终点和里程。为覆盖全部文案可使用测试掩码 31。名称对照表见 ExpectedLabels.swift.in。原生测试只在隔离的临时副本附加只读属性，网页测试通过 WebKit 读取可见标题。旧 09 负对照在山地车短线的里程处准确失败，见 359。10 在同条件下得到 40 张原生组件预览和 12 张网页预览，见 360、361。

## 首次失败保留

035a 是带本机模拟插件的专用副本。受测应用中 6,053 份输入可完全回放，17 次进入游玩首步四轴均为零，仍有暂停事件重复及同帧唤醒继续的问题。严格检查失败记录见 286、287，复验见 288、297 至 301。不能用后续的脚本通过替代 Player 或手机验收。

0.1.37 的 037a 同类副本复测见 311。遮挡期间不推进，恢复可见后等待 341 帧才继续，17 次开始或继续后第一步四轴清零。动作以游戏日志为准，日志没有物理按键按下的时间。306 保留最初离线样本第三轴格式有误的失败，310 修正样本后再测。326 保留一次测试辅助代码替换位置不唯一，修正后重新运行了整套预览。
