# ALTITUDE｜折云山

在同一座山上沿回声公路跑一段雨夜拉力，再从峡谷里飞过赤弓桥。第三人称单人游戏，主平台为 Apple Silicon Mac。

当前源码版本 **0.1.165**。本次重点是赛车和轻型飞机，滑雪、山地车速降和翼装飞行仍可选。可用键盘游玩，手机控制器为可选项。

## 从源码开始

使用 Unity Hub 安装 Unity 6000.7.1f1 和 Mac 构建支持，按 Git 仓库克隆到可写目录。用 Unity Hub 打开仓库根目录，等待包导入，打开 [Echo 场景](Assets/Altitude/Scenes/Echo.unity) 后按 Play。渲染管线为 URP 17.7.0，依赖版本见 [Packages](Packages/manifest.json)。

在 Mac 上生成独立应用时，先关闭该项目的 Unity 编辑器，再从仓库根目录运行以下命令。脚本按 Unity Hub 默认路径查找编辑器，要求有 Git 和 Apple 命令行工具，使用本机临时签名。

```sh
mkdir -p .work
zsh Tools/bake 0.1.165
open Builds/0.1.165/ALTITUDE.app
```

构建脚本保护已有版本。再次构建请用新的三段式版本号。仓库不含安装包、玩家存档、构建缓存或本机测试录像。

## 第一局

| 操作 | 键盘 |
| --- | --- |
| 选择项目 | 方向键或 1 至 5，1 为赛车，4 为飞机 |
| 更换载具、路线长度、计时或自由模式 | V、L、空格 |
| 出发、暂停、复位、重试 | 回车、P、退格、R |
| 赛车 | W 油门，S 刹车，A / D 转向，Shift 手刹 |
| 飞机 | 左右倾转，下拉升，上俯冲，W / S 油门，方向加 Shift 横滚 |
| 切换控制器 | T 网页扫码，M 原生体感手柄，K 键盘 |

建议先试 R2 后驱车短线。入弯短拉手刹，松手后稳住车身，观察漂移计分。飞行可用岚隼做横滚，拉平后瞄准下一个门心。手机请在可信 Wi-Fi 下使用，原生体感手柄需自行签名安装。详见[手机试玩卡](Tools/Phone/试玩卡.md)。

## 开发入口

- [版本进度和测试边界](docs/STATUS.md) · [上一版记录](docs/History/0.1.153.md)
- [载具模型和重建脚本](Models/Flagship/README.md) · [物理测试](Tests/Flagship) · [手机控制器](Tools/Phone/README.md)
- [开源组件与许可证](docs/复用.md) · [场景素材来源](docs/PolyHaven.tsv)

保留各第三方组件及素材原有的许可与署名。本版本没有为其余项目内容新增授权条款。
