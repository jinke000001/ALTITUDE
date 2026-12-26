# 折云山 · 运动主体

两套原创模型，米制。源文件用 Blender 5.3 编辑。运行时资源为 `Actors/Enduro` 和 `Actors/Scout`。同名 JSON 记录每个零件的世界枢轴、父级、默认旋转轴、面数及所用色号。材质名 `A_RRGGBB` 含 sRGB 色值。JSON 的 `materials` 每项依次为粗糙度、金属度，无外部贴图。导出时按 -Z 前、Y 上，FBX_SCALE_ALL。下列轴、位置均为**源模型**右手坐标，X 右、Y 前、Z 上。Unity 实例应保留导入时静态旋转，在此基础上叠加局部旋转，先用车头、机头确认方向。

## Enduro 003

车体原点位于两轮间的地面中心。23 个网格，36,808 个三角面，18 种颜色。

|零件|驱动要点|
|---|---|
|Frame|根对象。宽 0.866 m，长 1.98 m，高 1.745 m|
|WheelRear / WheelFront|对应 (0,−0.62,0.37) 和 (0,0.62,0.37)，半径 0.37 m，绕 X 滚动|
|Swingarm / Fork|后摇臂绕 X，前叉绕 (0,−0.44,0.90)，子轮随动|
|Crank / PedalL / PedalR|曲柄中心 (0,−0.176,0.358)，长 0.17 m，水平滑行。向前蹬踏时脚踏绕 X 反向补偿曲柄角度，靴跟随脚踏|
|Pelvis / Torso / Head|分别为髋、腰、颈。头盔支持俯仰及左右转头|
|Thigh / Shin / Boot、UpperArm / Forearm / Glove|按 L/R 成对。大腿小腿互为父子，靴跟随脚踏。上臂前臂互为父子，手套随车把。大幅动作需按腕踝目标做双骨反解，当前没有自动骨骼动画|

## Scout 002

高翼尾轮式轻型机，机体中心为原点。11 个网格，34,716 个三角面，15 种颜色。

|零件|驱动要点|
|---|---|
|Airframe|根对象，翼展 10.8 m，含航灯宽 10.82 m，长 7.34 m|
|Propeller|中心 (0,2.246,−0.023)，绕 Y。桨半径 1.034 m|
|AileronL/R / FlapL/R|左右副翼相反转，襟翼同向转，局部 X|
|Elevator / Rudder|升降舵两片联动绕 X。方向舵连同尾灯绕 Z|
|WheelL / WheelR / WheelTail|均绕 X，主轮半径 0.255 m，尾轮 0.133 m|

车架蓝绿 145567，外套橙 E85008、米白 F1E9D9，护目镜 273B52。飞机机身 F2E5C9，翼尖 E64D20，深蓝玻璃 213348 / 38536A，左右翼灯 F63220 / 23D786。玻璃用不透明反光材质。

## 本地复现

在 ALTITUDE 根目录执行下列命令，最后一项应为从未出现过的三位版本号。生成物写入 `.work/Actors/stage`。预览图进入 `Evidence/Actors`，均为 Blender 棚拍，Scout 追尾图另演示轻微侧倾与舵面偏转。

```bash
Tools/Actors/proof bike 010
Tools/Actors/check Enduro 010
Tools/Actors/proof plane 010
Tools/Actors/check Scout 010
shasum -a 256 -c Evidence/Actors/*installed.sha256
```

校验先在工厂空场景加载 .blend 的网格，再在另一个空场景导入 .fbx，核对几何、法线朝向、父级、零件名、材质名、枢轴及包围盒。Scout 的四条开放色带为两侧机身贴花。首版与改版预览、往返日志已分别留存。Unity 端的导入方向、着色、动画和性能需独立验证。
