# 翼装视角和动作回归

正式拷贝来自 `Release/WingView.cs`。本轮与 `Assets/Altitude/Motion/WingView.cs` 都是 SHA-256 前缀 `bd1e4abc8ed0`。Candidate 保留第一次成功编译的姿势，Revision 保留 0.1.21 试飞姿势。其它文件都是离线工具，不拷贝入 Assets。

在 ALTITUDE 根目录运行，标签换成未用过的名字。Blender 用工厂空场景、后台 CPU 两线程，只读 FBX。编译使用本机 .NET 10.0.203 和 Unity 6000.7.1f1 参考程序集。不会拉包或运行 Unity。第二次重跑前可用新标签保留结果。

```sh
bash Tests/WingView/blender geometry
python3 Tests/WingView/build.py verify03 probe Release
python3 Tests/WingView/build.py compare03 probe Revision
python3 Tests/WingView/windows.py verify03 compare03
bash Tests/WingView/blender preview verify03 course-glide course-bend course-canopy course-touch:body course-result:side
```

## 本轮检查

- `Evidence/WingView/check02/run.log` 为通过记录，`views.txt` 同 `old02` 对照，`sha256.txt` 记录来源。实际 FBX 的 17 个部件先还原绑定轴，逐帧运行项目 SportRig 和 WingMotion，用独立数学校验旋转、透视及顶点边界。覆盖导入前后向翻转、多层 90° 旋转、左右镜像、暂停、重开、陡冲和大倾角开伞。角色髋部接地点为平地上方 0.96 m。模拟输入和数值视窗不会验证 Unity 帧率、设备延迟、地形挡镜或真机体感。
- 飞行试验用相同的 1.5 m/s 上升气流和目标。16∶9 连续轴 60 Hz、16∶10 离散按键 30 Hz 的首 5 秒门中心在屏底起 50% 至 67%。15 至 24 秒水平线上方至少保留 15% 画幅，距离目标大于 45 米时，门中心高于人物顶端至少 5.9% 画幅。另测 21∶9 120 Hz 和 4∶3 60 Hz 的持续极限输入。手到吊带线、双鞋底离地误差分别小于 1 毫米。落地收伞为整套悬挂系统的姿态和尺度变化，未模拟软布褶皱。
- 0.1.21 `stone-a` 实机图中起跳 0.1 秒目标被人体遮住，2.7 秒移出画面。0.1.22 `stone-c` 已目视复核 2.70、15.01、20.01、24.21、60.51 秒。石门、天际线及靶心可读。20 秒左右右下框线仍与右肩白带短暂相交。脚部数值检查假设平地，不扩大为斜坡验收结论。
- 首轮 `pose01` 手到背带偏差约 24 厘米，鞋底低于地面 6 至 8 厘米。增加双骨关节和鞋底校正后，`edge01` 发现收伞向侧面转时挂点浮离背包，Release 已按偏转埋入双挂点。`check01` 在 193 个物理步处把第 192 步渲染与第 193 步比较，暂停断言失败。补采未呈现的物理步再比较后，`check02` 三种状态暂停和重试的各部件及镜头一致。
