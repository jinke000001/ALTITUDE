# Mac 独立版 · 一次配对切换五项

仅限本机模拟。使用正式版的托管 DLL、游戏循环、输入系统及固定版本的 Mac 输入门控。隔离副本使用内存手柄和虚拟 M 键，不开网络，不读取个人输入，不生成二维码。它只进各条长线的开头，切换两次输入再返回短线。测试包含十次选线、一次中断、十次触控与体感切换、校准、暂停和恢复。菜单操作和模拟传感器在进程内完成。真实扫码、蓝牙或 Wi-Fi、屏幕呈现、手到画面延迟、帧率和 iPhone 均需另验。

在工程根目录，先单独核对版本，分发副本前确认 app.sha256 和 Assembly-CSharp.dll 对应这个版本。以下命令在新的标签下运行，示例标签未运行。运行期间只开这一个测试 Player。

```sh
set -e
v=0.1.92
rev=5c54602
tag=092-try1
python3 -B Tests/Phone/Player/Assemble.py --revision "$rev" --app "Builds/$v/ALTITUDE.app" --mask 31
python3 -B Tests/Phone/Player/Assemble.py --revision "$rev" --app "Builds/$v/ALTITUDE.app" --mask 31 --build "$tag" \
  --manifest "$(/usr/bin/shasum -a 256 Evidence/$v/app.sha256 | cut -d' ' -f1)" \
  --managed "$(awk '/Assembly-CSharp.dll$/ {print $1}' Evidence/$v/app.sha256)"
python3 -B Tests/Phone/Player/Batch.py "$tag"
python3 -B Tests/Phone/Player/Review.py "Evidence/Phone/player-$tag-synthetic"
python3 -B Tests/Phone/Player/Resume.py "Evidence/Phone/player-$tag-synthetic"
```

Assemble 仅支持已复核的 11c 对应接收器版本，保留原包和独立副本清单。普通上屏复验可单独使用 Assemble 打印的命令，在前台手动按 M，结束后退出再用 Review 检查。批处理则直接运行 Batch，挂载独立的 Unity 测试程序集，由同一进程的虚拟键盘请求一次 M。两种入口必须使用各自的新标签。测试程序集不进入 Assets、Builds 或正式签名。controller-ticks.csv 只作逻辑记录。任何一次失败保留原始日志，另取新标签再试。
