# 西坡环线候选

离线试验，独立于 Unity 正式工程。出发点沿用雪鞍站，9 米后走西坡约 3.17 公里，在旧线 84 米处合流。原速降、接力及巡游继续用短线。环线先循山脊抬升至约 277 米，经过落叶松林和雪溪木桥，再从西侧谷底回到松针弯。地形只开谷，不填高。

## 接入

1. 新增同目录 WestRide、WestCut、WestMesh、WestWorks 四份 C# 文件。在 Motion 中用 Integration 内对应三份覆盖候选分支里的 BikeMotion、BikePilot、Downhill。三份文件由 adapt.py 按接入前本地提交 5ca054c 生成。正式输入按 120 Hz 更新，压低与松开沿用旧键位。新增的上坡蹬踏只在环线且有轮胎接地时作用，制动可停车。无朝目标强制转向或自动选支线。
2. 使 Valley 增加 readonly 字段 `public readonly WestCut.Treeline Limits;`，在 RideBench 后、光照烘焙前调用 `Limits=new WestCut.Treeline(heights,ridebed,N,X0,Z0,Step);`。对西边界以外的地形也只调用一次 WestCut.Sculpt。可将原 Backcountry 改作 BaseBackcountry，再以 `public static float Backcountry(float x,float z)=>WestCut.Sculpt(x,z,BaseBackcountry(x,z));` 包装。勿重复雕刻已入网的高度。
3. Integration/NeedleTrail.patch 仅调整旧地形接缝路肩，移走落在新路上的石头、树和落叶，保持随机序列。在 Stages 的每个旧 NeedleTrail 建造后、森林提交前追加 `new WestRide(world.land.West).Build(s,world,close,world.land.Limits);`。布尔值 close 与原场景一致，远景用于飞行碰撞。随主工程变量名替换 s、world。
4. 只有选择长线且非巡游时传 `new Downhill(s,world,log,tour,true)`。其余四参数调用仍是原短线。独立成绩键、菜单和地图由主程序集选择。长度读 Downhill.Length，长线地图按 WestRide.Way(s,high) 取样，分道站距为 453、1175、Added+199 米。在计时模式用默认 -altBranch wood、earth 或三位大写组合 RLR / LRR 等控制回放用的三次选线。第一道右为石板，第二、三道右为木桥。
5. 仅以上四个 West 文件、三个 Integration 源码和一份补丁用于接入。其他文件为离线测量，尤其 Stub.cs 和回归用旧版同名替身不得复制到 Assets。若正式 BikeMotion、BikePilot、Downhill 或 NeedleTrail 已有新改动先对比，不可把快照直接覆盖到新版。

## 复测

在项目根目录运行 `python3 Tests/WestRide/run.py <新标签> terrain mesh qa lane lag`。输出在 Evidence/Headwaters/ride-标签 和 .work/Headwaters/ride-标签，旧目录不会被覆写。旧线及路肩对照锁定本地提交 5ca054c，复测时只读取 Git 对象。输入默认 Evidence/0.1.32/saddle/surface.bin，可用 WEST_SURVEY 指向同样格式、尚未雕刻环线的最新高度导出。编译使用本机 .NET 10、Unity 6.7 的托管数学 API 和离线依赖替身，未启动 Unity。

- run.log、routes.csv、runs.csv 和 restart.csv 记录分岔、延迟、复位及原短线逐帧对照。数字键每 12 个物理步更改一次，双轴无延迟时逐步更新，滞后组每 10 步更新。hold、mash 和 turn 保留正确转向等其他驾驶员输入，zero 才是完全零输入。模拟延迟不能代表 iPhone。
- cover.csv 检查 5 米地形三角面的净空，joins.csv 对近景路面实际三角形和脚下高度作差。旧路使用固定噪声 0、0.5、1 三种压力输入，木板间隔单独计数。低于旧坡的树高先做压力采样，再运行原 Canopy 的树干与枝叶网格生成函数，读取提交渲染前的所有新顶点。导出网格之外、镜头视线、地形着色、树叶透明处和可见批次仍要看独立版。
- 编译顺序是 day.log（含实际工程 RiderRig、Canopy、Talus、Fanions 及补丁后 NeedleTrail），bindings.log，build.log。测试程序耗时仅表示离线 CPU，不能折算成独立版帧率。

## 读取 Mac 独立包的实装网格

默认模式仍测早期草案。新坡度和三处分道选线用 `python3 -B Tests/Challenge/Climb/run.py 新标签 base,original-91,brook-91c,current all`，以 15462ca 为地形与操控对照。通过 `Tools/ride 版本 west 新场次 -altGrid 1 -altRecord 1` 获取实际三角网格，再用 `WEST_BUILD=live WEST_TRIANGLES=Evidence/版本/新场次 python3 -B Tests/WestRide/run.py 新标签 terrain mesh qa lane lag brief`。从短线 bike 再抓一份。读取未裁剪的场景局部坐标并转换到世界坐标，离线检查未选线围栏、路肩石块和树根、支撑梁、水位及桥面。接缝和桥板有窄缝，测量会单报。离线结果不等同于 Mac 成绩。若工具报旧版 legacy motion，核对是否使用了含停下选路行为的 15462ca。
