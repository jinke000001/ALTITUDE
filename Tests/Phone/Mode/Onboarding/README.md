# 11b · 第一次扫码

候选尚未合入。Mac 提示需随新包验图。以下操作指引适用于接入候选后的版本。

1. **Mac**　在路线选择页按 **T**。iPhone 与 Mac 使用同一可信 Wi-Fi。网页触控通过局域网明文传输，请勿分享链接或码。
2. **iPhone**　用系统相机扫码，点开链接。看到「触控已连接」后横握手机。如果画面没转，在控制中心查看「竖排方向锁定」。[苹果扫码说明](https://support.apple.com/zh-cn/102680)和[横屏说明](https://support.apple.com/zh-cn/118226)。
3. **iPhone**　选回声公路，松开手指，点「松手回正」，再点「出发」。左手拖动转向，右拇指按油门。

想用体感时，先按[安装说明](../安装手柄.md)完成本人设备的签名和安装。建议在 Mac 复制整个 `Tools/Phone` 到独立文件夹后，再打开副本里的 `iOS/AltitudePad.xcodeproj`，保留同级的 Shared 文件。Mac 按 **M**，在「折云山手柄」点「扫描体感连接码」。长边水平，屏幕朝自己，与桌面约成 45–60°。保持这个角度点回正。网页没有体感入口。

|看到的情况|接下来做什么|
|---|---|
|手柄 App 扫到网页，或系统相机只显示文字|返回，别搜索或转发。Mac 按 **M**，用手柄 App 扫新码。|
|网页打不开或弹出安全警告|返回，别跳过警告。Mac 按 **K** 用键盘。已装手柄时可以改按 **M**。|
|手柄 App 相机或本地网络未获许可|可直接改用 **T**。若希望重新授权，在 iPhone「设置 → 隐私与安全性」查看对应项目。返回手柄后，再点扫码或「重新连接」。[相机权限](https://support.apple.com/zh-cn/guide/iphone/-iph168c4bbd5/ios)和[本地网络权限](https://developer.apple.com/documentation/technotes/tn3179-understanding-local-network-privacy)。|
|体感页面提示收不到动作|在可切换的版本点「改用触控」，松开手指，回正后再继续。|
|码已过期|重新按 **T** 或 **M**，用对应入口扫新码。|

## 给接手人的验证入口

两份补丁可以独立使用。基线 `aae2ea3`。核对同名 `.sha256` 文件中每行的原散列和目标散列，保留旧插件和旧游戏包。先对选择的补丁运行 `git apply --check`。以下为后续接入命令，**未在主工程执行**。

```sh
git apply Tests/Phone/Mode/11-first-use.patch
git apply Tests/Phone/Mode/11-mac-pair.patch
Tools/Phone/build-mac.sh install
Tools/Phone/build-ios.sh
```

第一份涉及三份 Swift 源文件与网页。第二份只改 Mac 扫码页文案，可选。关闭 Unity 后再执行 install，重新构建 Mac 游戏。iOS 编译不签名。仅回滚已应用的补丁，用 `git apply -R --check` 核对后 `git apply -R`，重建相应端。若后续有改动，须先比对散列再恢复。

从项目根目录运行下列离线测试。两条截图命令的系列名称每次需换新。合入后可省去 `--stage welcome-11b`，改用当前源。此处截图是 Mac 模拟画面。

```sh
python3 -B Tests/Phone/Mode/Onboarding/Verify.py consent --stage welcome-11b
python3 -B Tests/Phone/Mode/Onboarding/Verify.py native --stage welcome-11b --series fresh11n
python3 -B Tests/Phone/Mode/Onboarding/Verify.py web --stage welcome-11b --series fresh11w
python3 -B Tests/Phone/Mode/Model.py --stage welcome-11b
python3 -B Tests/Phone/FirstUse.py --root .work/Phone/welcome-11b
```

本机证据在 `Evidence/Phone`。373–375 保留修前结果，379 复现首版在本地网络拒绝后仍自动重连。380 的 25 项模拟回调、381 的 18 张原生图、382 的 12 张 WebKit 图通过。383 和 385 是隔离 Mac 插件和无签名 iOS 编译，384 是首次脚本路径失败。386 和 387 分别覆盖新旧网页菜单。389 通过 1,873 项离线检查。388 保留旧文案断言失败，390 和 391 的新旧定时回归均通过。392 已在隔离副本逐字节恢复两补丁。未接入 iPhone，未验证实机授权、Safari 首次加载或手机扫码用时。
