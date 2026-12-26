# 逆流延伸线

候选文件为五个 `Headwater*.cs`。保持 AirTrack、AirPilot、ValleyFlight 与 2,312 m 逆流短线。长线标称 17.14 km，共 44 道门，贴河和高线的水平里程约为 17.14、17.38 km。入口和水源点不属于独立场景。

## 接入

1. **航程**　`HeadwaterTrack` 的 Entry 保留原飞行实例。Reset(false) 开始，Reset(true) 在上个已通过的门恢复。先记住 Craft.Position，再按原顺序 Fly、Margin、OutOfPlay、Advance(previous)。发生碰撞时不能再判过门。第 8 门后继续复用同一架飞机，未重置速度。使用 Progress 和 Count，不要在北段复用旧 Scout 的 Z 距离反向判定。参考线只服务位置估计、地形和测试员，不改玩家方向。中性升降舵在河谷中心有有限爬升补偿，手动升降优先。
2. **航门**　Target、Alternate 是当前和备选位置。第 20 门开始，低线与高线共面不重叠，过门才决定 Outer。21、22 门沿已选航线，23 门合流。判分用实际过门位置 LastCrossing，高线过第 20 门时应比较高线中心。Gate(n,outer) 的 n 是新增门的零基下标。原有桥上桥下依然记录 Under。可将 8、23 门当分段点。
3. **测试输入**　`HeadwaterPilot.Read(track,over,outer,digital,out turn,out pitch,out gas)` 每个物理步读取，Brake=0，Keys=digital。原八门由 AirPilot 接管，后段只返回输入轴，不读取门通过权。复位或输入清空时同步 pilot.Reset()。数字输入前段沿用 10 步间隔，新段为 12 步，120 Hz。
4. **地形**　`HeadwaterValley.Sculpt(x,z,baseY)` 在 Valley.Land 的 z≤1940 范围末尾应用一次，另在 Valley.Backcountry 的 z>1940 所有返回路径应用一次。不要重复。x≥800、x≤−440 且 z≤4110 的雪碗区域不改。只对 z>1940 使用 HeadwaterValley.Water 与地表取大，河外无水返回 −10000，HUD 高度应减去最终地表。
5. **北侧网格**　每个 Valley 实例创建一个 `HeadwaterPanels(N)`。Horizon 中每次 `id=mount.V(point,Color.white)` 后、跳过 ring=0 之前执行 `bool cut=v==Depth-1 && panels.Edge(u,id,point)`。原 mount.Q 仅在 !cut 时执行。最后在 Spawn 之前调用 `panels.Append(p=>mount.V(p,Color.white),mount.T,Backcountry)`。FlightSurface.Height 的 z>1940 分支先查 panels.TryHeight(x,z,out var h)，失败才退回 Backcountry，再与当地水位取大。程序对未改变的远景面、细分面及连接扇形使用与网格一致的三角形。
6. **水带**　与 LakeShore 原水面使用相同材质和绕序。从 HeadwaterLine.Seam 至 Source 每 10 m 一行，j=−4…4 取 f=j/4f，位置 Sheet(s,f)，UV.x=f，UV.y 可取 Clamp01(Abs(Level(s+2)−Level(s−2))*.28f)。末端超出计时终点以容纳冲线镜头。旧网格交界 33 个样点最大误差 0.000225 m。

## 复验

```sh
python3 Tests/Headwaters/run.py fresh lag grid rings
```

仅使用 .NET 10、Unity 6000.7.1f1 的托管数学程序集、Evidence/0.1.23/through 的原始独立版飞行与地形导出。没有打开 Unity 或独立版。新段基底用两种压力高度替代 Unity 的噪声实现，独立版仍需复测真实地形、植被、画面和设备性能。输出写在 Evidence/Headwaters/标签，原始源码及构建在 .work/Headwaters/标签，不覆盖旧标签。

- 固定几何 8 种桥上/下、原河道/高肩、双轴/数字键组合均 44/44 核心通过，262.42–281.73 秒。旧 4 种组合逐步完全一致。原独立版导出 4,696 步的最大位置偏差为 0.000127 m。逆向、平行、越界、跳过、重复过门和分支锁定用单独合成几何夹具测试，没有将夹具用于飞行。
- 8 次故意碰撞或漏门恢复完成。另有逐门复位测试。无输入、仅满油、旧段后只横滚、只升降都不能完成。首轮 first 错把两条分路按单阈值切换，偏差读数会跳到 174 m，且外线合流过晚。fork 起按离当前门段最近的支路估算，过门才确认路线。
- 200、300 ms 额外指令延迟在旧第四门后各有 2 组撞障碍。仅在新增段注入 200、300、400 ms 时 24/24 完赛。间歇性轴归零并非断线重连测试，不能代替手机成绩。
- 只在现有远景网格采样会挡住河心 603/2901 点。局部分割增加 9,978 顶点和 19,956 个三角形，固定环境中河心及两个半河宽共 8,703 点均未露出河床。验证共享边、顶点绕序和重心高度，未用几何检验代替实际画面。
