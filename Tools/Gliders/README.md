# 雪碗和峡谷人物

Models/Gliders 包含米制 Blender 原件和每件的世界枢轴 JSON。Assets/Altitude/Resources/Gliders 只安装已复检的 FBX。全部为本工程原创几何和材质，按交接图 02、05 构造，无外链素材。Blender 的 +X、+Y、+Z 分别是人物右侧、前进、向上。使用 SportRig 测前后关系并保留导入旋转，避免对子节点直接覆盖局部欧拉角。各子件使用 A_RRGGBB 材质。

|资源|枢轴和动作|预览|
|---|---|---|
|Alpine 004|Pelvis 在两板底之间，Body 在髋中心，Helmet 在颈根。用 Helmet 与 Body 的前后差 0.239 m 校轴。Thigh_L/R → Shin_L/R → Ski_L/R 从髋、膝到踝，靴子随板动。UpperArm_L/R → ForeArm_L/R → Pole_L/R 从肩、肘到握把。alpine.py 中 bank() 用两段逆运动学压弯并贴板。|[压弯](../../Evidence/Gliders/Alpine-004-turn.png)|
|Swift 003|Pelvis 在髋，Helmet 与 Body 前后差 0.554 m。Shin_L/R 含鞋，ForeArm_L/R 含手。Wing_L/R 随同侧上臂绕前向小幅转动，预览约 2°。Tail 随髋，Pack 跟上身。大幅度独立扭动会使硬分件接缝外露。|[倾侧](../../Evidence/Gliders/Swift-003-turn.png)|
|Chute 002|Lines 根挂在伞包上方约 0.07 m，Canopy 中心在根上方 4.465 m。全伞宽 7.125 m，高约 4.76 m。两根背带已经连线，部署时缩放整个模型。伞面和绳索为静态展开形状。|[伞面](../../Evidence/Gliders/Chute-002-above.png)|

预览均为 Blender 5.3.0 后台 CPU 渲染。FBX 保留中立姿势。第一版滑雪压弯时靴子与小腿错位，第二版露出衣摆，后续改用关节解算、调整靴口及腰围。翼装第一版腿间翼尾缘被多边形填平，改为闭合上下表面的对应边。各轮图和回读日志保存在 Evidence/Gliders。验收记录包括层级、枢轴、名称、三角数、材质、封闭几何朝向、目镜方向。开放表面限镜片、板贴及进气口装饰。Unity 中的动作和呈现由主程另验。

在项目根目录执行 Tools/Gliders/proof Alpine 005 可生成新候选，编号使用未占用的数字，输出留在 .work/Gliders/stage。执行 Tools/Gliders/check Alpine 005 > Evidence/Gliders/Alpine-005-rt.log 核验。python3 -B Tools/Gliders/install.py Alpine 005 会拒绝覆盖不同内容的正式文件。使用 shasum -a 256 -c Evidence/Gliders/Installed.sha256 核对本次九份文件。
