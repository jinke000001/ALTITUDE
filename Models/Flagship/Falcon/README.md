# ALTITUDE · 岚隼

v01 · 第 06 次构建 · Blender 5.3.0

Lansun.fbx 用于引擎导入，Lansun.blend 保留可编辑网格与材质。设计质心取机体基准原点 (0, 0, 0)。翼展 10.800 m，机长 7.340 m，含起落架总高 3.081 m。三叶桨，低翼，双座，固定式前三点起落架。左翼底面主色为暖橙，右翼底面主色为深蓝。翼梢位置灯左红右绿。

## 对象与枢轴

坐标单位为米。Blender 中 X 向右，Y 向前，Z 向上。FBX 采用 -Z 前向、Y 向上、FBX_SCALE_ALL。

| 对象 | Blender 轴心 (x, y, z) | 本地转轴 |
|---|---|---|
| Fuselage | (0, 0, 0) | 固定机身 |
| Propeller | (0, 2.246, 0) | Y |
| AileronL | (-3.91, -0.827, -0.092) | X |
| AileronR | (3.91, -0.827, -0.092) | X |
| Elevator | (0, -4.320, 0.392) | X |
| Rudder | (0, -4.398, 0.886) | Z |

左右以飞行员朝机头方向为准。六个网格共 55,020 个三角面。inspection.json 记录源文件与 FBX 重新导入后的尺寸、材质、原点、轴向、转动和 SHA-256 检查。clearance.json 在回读网格上对螺旋桨取 0、20、45、60、80、100、120 度，对各舵面取 -18、-9、0、9、18 度。27 次机身与活动件、290 次活动件两两组合的三角面相交抽检均通过。结果仅覆盖所列离散角度，不能当作飞行力学数据或连续碰撞保证。

## 复建

在解压目录中运行以下命令。将 blender 替换为本机 Blender 可执行文件路径。结果写入 Lansun/rebuild。

```
blender -b --factory-startup --disable-autoexec --python-exit-code 1 -P src/lansun.py -- rebuild
blender -b --factory-startup --disable-autoexec --python-exit-code 1 -P src/check.py -- Lansun rebuild
blender -b --factory-startup --disable-autoexec --python-exit-code 1 -P src/clearance.py -- rebuild
blender -b --factory-startup --disable-autoexec --python-exit-code 1 -P src/render.py -- Lansun rebuild studio
blender -b --factory-startup --disable-autoexec --python-exit-code 1 -P src/render.py -- Lansun rebuild chase
```

预览在 Cycles 离线渲染。追尾图使用 19 度滚转、舵面偏转和螺旋桨运动模糊。地景、相机与运动关键帧只用于出图。Unity 接入时请按材质名映射清漆、Glass 座舱盖和位置灯发光，绿色灯使用 A_00E79B。未在 Unity 或接收端进行运行时测试。
