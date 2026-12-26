# 折云山 ZY-4B

2026-12-24。原创掀背拉力车，沿用现有四轮枢轴和红色山脊标志。以概念图 `01-rally.png` 与 0.1.11 的 `wall-2/r01-005-059500.png` 作为追尾视角参照。车身曲面、灯腔、钣金收口、轮圈、扰流翼和细节为本项目新设计。

- `ZY4B.blend` 是可编辑母版。Blender 5.3.0 后台空白工程，米制，X 向右、Y 朝车头、Z 向上。车身和四轮分属 5 个集合，共 518 个可编辑网格对象。轮组各件共享所属车轴的旋转中心。
- `ZY4B.fbx` 是导出件。FBX 轴向 −Z / Y，FBX_SCALE_ALL，输出 Shell、WheelFL、WheelFR、WheelRL、WheelRR 共 5 个网格。兼容 CarModel.cs 的已有配色和 A_六位颜色，分色处保留不同 UV。使用现有 ZY4 的材质导入、轴转换和 Read/Write 设置，保留原 .meta。车壳和灯光材质由游戏替换。所有细节来自几何与材质，无外部文件依赖。
- 比较图在 `Evidence/RallyB/A`、`first` 和 `final`。同一后侧机位用 rear.png，正后用 back.png。light 目录按游戏的相机单面、投影双面复核。chase 为近景，game 为接近游戏视角的 16∶9 棚拍。图片全是 Blender 重新导入 FBX 的渲染，Unity 独立版以实际构建另验。

## 固定版本自测

轮心沿用现有动力学。前轴 y = 1.12，后轴 y = −1.45，左右 x = ±0.814，四个 z = 0.349，复测误差小于 0.1 mm。轮胎目标直径 0.698 m，实际 0.69835 m，四轮最低点均 −0.173 mm，误差在 1 mm 内。含后视镜的全宽 2.214 m，含排气管的全长 4.220 m，含天线的总高 1.639 m。排气口比车体碰撞半长多出约 19 mm。

|测量|原 ZY4 FBX|ZY4B FBX|
|---|---:|---:|
|三角面|43,406|37,522|
|网格|5|5|
|近零面积三角面|64|0|
|异常面法线|0|0|

首轮单独证明脚本找不到同目录模块，第二轮单面检查的变量名冲突，分别保留首次错误。A03 直行间隙正常，采样转向时前胎内沿与底板重叠。A04 将底板改成较窄的传动通道、中段护板和前舱护板。从交付源档和 FBX 重新读回，分别对每轮试转 6 对姿态，前轮含 0°、±11°、±32° 转向，后轮只自转。轮胎网格与车壳在这 24 个采样状态中均没有三角面相交。试验使用独立矩阵，不写回模型。未覆盖连续行程中的每个姿态及车身侧倾。

## 复验

在 ALTITUDE 根目录执行，每次使用新输出目录名。脚本仅使用独立 Blender 工厂空白后台和 2 个 CPU 线程。audit 的 baseline 读取当前运行时 ZY4，替换后以存档的 `Evidence/RallyB/final/baseline.json` 对照，原始 FBX 的 SHA-256 为 `fd5552153f38b607784f8258c8c5ae43563c46b9d238ed2e30fc3dcd8950af6f`。

```sh
bash Tools/RallyB/check new-check Models/RallyB
bash Tools/RallyB/look new-review Models/RallyB/ZY4B.fbx urpcull chase chase-night rear rear-clay front back top side nose game game-night
bash Tools/RallyB/bake new-build
shasum -a 256 -c Evidence/RallyB/fixed.sha256
```
