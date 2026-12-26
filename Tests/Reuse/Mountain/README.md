# 固定版物理对照

建议试用缩小转向和抬头增益的翼装模型，滑雪先用本作 SkiRun B。地图、缆车和幽灵车只参考逻辑。此目录位于 Unity 工程的 Assets 以外，隔离使用。切勿把测试用的 UnityEngine 数学替身、完整测试目录或上游项目覆盖到 Assets 内。

## 可复查来源

- Mountain Game 固定 3a27a04c1f64eb1fe38af6ccc33cb5b763244b35。Upstream 内 5 个源文件和 LICENSE 与提交对应的 Git blob 一致，未改动。若提取其中的代码，保留 Yiğit Sarp Avcı 的 2026 年版权和完整 MIT 许可。[代码许可](https://github.com/yigitsarpavci/mountain-game/blob/3a27a04c1f64eb1fe38af6ccc33cb5b763244b35/LICENSE)
- ValRally 固定 5e93ed151d05e1b5952d863a1b60c9deb50806af。ValRally 内只有 Stage.cs、Ghost.cs 和 MIT 许可，作者 Riley，2026 年。未导入游戏或模组运行环境。[代码许可](https://github.com/rileyedward/valrally/blob/5e93ed151d05e1b5952d863a1b60c9deb50806af/LICENSE)
- Local 存放本项目开发方交给独立评测的两个 SkiRun 快照。每次只编译一份。MathShim.cs 提供单精度向量、轴角旋转、地球重力、ClothingFit 枚举和未调用的 SkyState.WrapHour 兼容入口。Probe.cs 用本地步进器调上游纯数学函数。原版场景、角色控制器、碰撞、相机、网络、音乐、音效、字体和地理数据均未导入或运行。

## 离线复算

以下新目录命令示例未运行。在 ALTITUDE 根目录使用项目已有 .NET 10 SDK 10.0.203，运行库 10.0.7。脚本会先验文件指纹，再用本机编译器直接编译，不拉包、不调用上游构建脚本、不启动 Unity。输出到 Evidence/Reuse/Mountain，对已存在的同名目录拒绝覆盖。首次使用自动生成固定 CSV。

```sh
python3 -B Tests/Reuse/Mountain/run.py trial-b --model b
python3 -B Tests/Reuse/Mountain/verify.py trial-b
python3 -B Tests/Reuse/Mountain/run.py trial-a --model a
python3 -B Tests/Reuse/Mountain/run.py trial-ghost --model ghost
```

本机已执行的目录为 01-physics、02-gain、03-local-b 和 04-ghost。最终入口重跑 05-fixed-b、06-fixed-ghost、07-fixed-a 后，6 组 CSV 与 3 份运行日志逐字节一致，见 reproduction.tsv。source-manifest.tsv 记录 35 个已读文件的上游版本、Git 对象与本地哈希。每份 snapshot.sha256 记录输入，run.log 记录结果。03-local-b/verification.log 检查丢步、非有限值、左右镜像及指令响应的相对顺序。稳定性和玩法验收仍需在固定独立包和真手机上做。

## 翼装输入和边界

初始坐标 (0,900,0)，初速度 (0,-14,37) m/s，无风。每条 12 秒，分别以 120、60 Hz 运行。Roll、Step、Nose、Brake、Turn 顺序和横滚、俯仰的输入变化率参照上游 SkiMode。方向 +1 右转，折云山俯仰 +1 拉起，传给上游的 pitch 取反。Step 已加重力。若交给 Rigidbody，须防止再加一次。不开火箭，未模拟开伞与地形。[WingsuitPhysics](https://github.com/yigitsarpavci/mountain-game/blob/3a27a04c1f64eb1fe38af6ccc33cb5b763244b35/Assets/Game/Scripts/Air/WingsuitPhysics.cs) [SkiMode](https://github.com/yigitsarpavci/mountain-game/blob/3a27a04c1f64eb1fe38af6ccc33cb5b763244b35/Assets/Game/Scripts/Player/SkiMode.cs)

| 120 Hz 指令 | 12 秒时高度 | 12 秒时速度 |
|---|---:|---:|
| 直滑 | 731.17 m | 39.99 m/s |
| 2 秒开始保持俯冲 | 282.89 m | 79.19 m/s |
| 2–4 秒俯冲后松开 | 589.63 m | 43.12 m/s |
| 同段俯冲，接 0.8 秒拉平 | 697.44 m | 37.17 m/s |

仅将 Turn 的时间参数乘 0.30，55% 侧倾一秒后的累计转向从 83.52° 降到 29.69°，满舵从 132.56° 降到 47.25°，后者 60 和 120 Hz 末航向差 0.0245°。原版只用 Step 和 Roll 在相同 55% 侧倾下仅 7.39°。独立调整 Nose 时间参数为 0.55 倍，满拉一秒时最低速度从 17.04 升至 22.49 m/s。这两项为独立参数试验。尚需实景验证组合增益、追尾舒适度、风、穿门、开伞、着陆和撞崖。

## 滑雪输入和边界

统一 Reset(0,0,10,0)，落差与水平距离之比 0.28，120 Hz，每组 1,440 步，10 组。Mountain 的 SkiPhysics 依赖 SkiSettings、ClothingFit 和两份 SnowConditions。本地积分器使用压雪平面、无风、2,000 米空气密度、默认 80 kg 与原版刻滑、接刃、侧滑、空气阻力和制动函数。只复现平面运动，缺雪地碰撞、天气和完整角色流程。原模型没有独立前倾轴，lean 保持与直滑相同。[SkiPhysics](https://github.com/yigitsarpavci/mountain-game/blob/3a27a04c1f64eb1fe38af6ccc33cb5b763244b35/Assets/Game/Scripts/Player/SkiPhysics.cs)

| 12 秒时 | Mountain 平面适配 | 本作 A | 本作 B |
|---|---:|---:|---:|
| 直滑速度 | 14.42 | 20.98 | 20.98 |
| 前倾速度 | 14.42 | 25.29 | 22.96 |
| 收身速度 | 21.62 | 25.29 | 25.29 |
| 第 4 秒开始制动后的最终纵距 m | 68.33 | 70.93 | 70.93 |
| S 转最终横移 m | +56.65 | −1.21 | −2.75 |

速度单位 m/s。上游积分器按偏航角速度转动，本作按目标方向回正。两者侧向轨迹不同，不能据此断言另一套走不完同一路线。B 的自研轨迹未到达 25 米边界，输入版本 176befa1 的独立 CSV 与开发方的 14,400 步逐字节一致。下一步用相同旗门、同机位和真实输入比较循迹误差、过门比例、制动距离、落地姿态和出弯速度，再定手感。

## 地图、缆车、资源管线与幽灵

- 原工程为 Unity 6000.6.11f1、URP 17.6.0，另含联网和编辑工具。MapDefinition 描述雪道、峰、站点，MountainShape 聚合地形、雪道、坡肩、山崖和站区整平。借鉴共享高度及走廊采样，桥面、桥下和洞口仍需独立三维几何。上游 WorldBuilder 会写 TagManager 并删除重建自己的资源，不直接在主工程运行。[地图](https://github.com/yigitsarpavci/mountain-game/blob/3a27a04c1f64eb1fe38af6ccc33cb5b763244b35/Assets/Game/Scripts/World/MountainShape.cs) [构建入口](https://github.com/yigitsarpavci/mountain-game/blob/3a27a04c1f64eb1fe38af6ccc33cb5b763244b35/Assets/Game/Editor/World/WorldBuilder.cs)
- LiftLayout 内的 LiftLoop 接受缆绳顶点，用时间和距离查表处理进站减速、转轮回程。LiftLine 和 LiftSystem 还依赖角色、登乘及场景。可先用独立闭环模型做地标，按净空和车厢间距验收。Blender 的 lift_parts.py 依赖 kit.py，调用恢复出厂空场景。未运行。LiftBuilder 能以基础形状替代缺失模型。[闭环代码](https://github.com/yigitsarpavci/mountain-game/blob/3a27a04c1f64eb1fe38af6ccc33cb5b763244b35/Assets/Game/Scripts/Lifts/LiftLayout.cs) [Blender 源码](https://github.com/yigitsarpavci/mountain-game/blob/3a27a04c1f64eb1fe38af6ccc33cb5b763244b35/Tools/Blender/lift_parts.py)
- 据上游清单，Poly Haven 岩石、纹理、HDRI 和列出的角色底模为 CC0，字体为 SIL OFL 1.1，音效包含 CC0、CC BY 3.0、CC BY 4.0。山体远景另有 Mapzen/AWS Terrain Tiles 数据来源和署名要求。FarRangeBuilder 在缺高程数据时有程序化备选。没有采用任何上述素材，若后续采用须按具体资源单独审核。[上游清单](https://github.com/yigitsarpavci/mountain-game/blob/3a27a04c1f64eb1fe38af6ccc33cb5b763244b35/README.md) [字体清单](https://github.com/yigitsarpavci/mountain-game/blob/3a27a04c1f64eb1fe38af6ccc33cb5b763244b35/Assets/Game/UI/LICENSE.md) [声音清单](https://github.com/yigitsarpavci/mountain-game/blob/3a27a04c1f64eb1fe38af6ccc33cb5b763244b35/Assets/Game/Audio/LICENSE.md)
- ValRally 的 StageTimer 清零高度。离线实验从 20 米桥下通过仍判过门和完赛，反向也能得分。GhostRecorder 在 350 ms 渲染间隔后把同一位置重复写三次。建议用有序、有高度和方向的三维门，在两个物理步间插值过门时间。幽灵每 12 个 120 Hz 步保存姿态，另记末步和重置断点，无碰撞。匀速 30 m/s 夹具中该方式将 0.1、0.2、0.3 秒采样从均为 10.5 米还原为 3、6、9 米。[Stage](https://github.com/rileyedward/valrally/blob/5e93ed151d05e1b5952d863a1b60c9deb50806af/ValRally.Core/Stage.cs) [Ghost](https://github.com/rileyedward/valrally/blob/5e93ed151d05e1b5952d863a1b60c9deb50806af/ValRally.Core/Ghost.cs)
