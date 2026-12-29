# ALTITUDE · 岚脊 R2

v01 · 第 05 次构建 · Blender 5.3.0

使用 R2.fbx 导入引擎，R2.blend 保留可编辑曲面网格与材质。单位为米，Blender 中 X 向右，Y 向前，Z 向上。FBX 采用 -Z 前向、Y 向上、FBX_SCALE_ALL。文件包含 Shell 和 WheelFL、WheelFR、WheelRL、WheelRR。左右以驾驶者视角为准，轮组绕本地 X 轴转动。卡钳随车身，轮辋与制动盘随轮组。车身主漆为 A_126266。灯光、雨丝和路面只存在于预览场景。

- 车长 4.199833 m，车高 1.339868 m，车身宽 1.909994 m，含镜宽 2.190000 m
- 前轮轴心 (±0.814, 1.12, 0.349)，后轮轴心 (±0.814, -1.45, 0.349)，胎径 0.698 m
- 62,166 个三角面。inspection.json 记录源文件与 FBX 重新导入后的实测结果、材质分离、轮心旋转抽检、文件哈希。SHA256SUMS.txt 包含逐文件校验值。
- 早期样件的灯组偏突出，车身偏长。当前版本调整后悬、侧裙和门缝，改为下沉灯腔并降低前灯高度。

## 复建

在解压目录中运行下列命令。将 blender 替换为本机 Blender 可执行文件路径。复建写入 R2/rebuild，保留交付源文件。

```
blender -b --factory-startup --disable-autoexec --python-exit-code 1 -P src/r2.py -- rebuild
blender -b --factory-startup --disable-autoexec --python-exit-code 1 -P src/check.py -- R2 rebuild
blender -b --factory-startup --disable-autoexec --python-exit-code 1 -P src/render.py -- R2 rebuild studio
blender -b --factory-startup --disable-autoexec --python-exit-code 1 -P src/render.py -- R2 rebuild chase
```

预览由 Cycles 在保存的模型上离线渲染。Unity 接入时请按材质名映射清漆、玻璃与发光。未在 Unity 或接收端进行运行时测试。
