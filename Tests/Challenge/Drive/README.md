# 回声公路与东坡驾驶交接

**优先试 Candidates/eb40-release25-damp6.patch，另用 eb40-yaw10-damp6.patch 比较手感。** 三份差异互斥，均以 r24 车体为基准，适用原件 SHA-256 为 `e66cf8b06d57aef3e91f810488176da20d7f4b49e83b7a9c0bcbf719233214b2`。本次只改隔离副本，正式 RallyCar、路、镜头、键盘及手机映射、计时和成绩均未改。

## 复现和取舍

平路加速至 33.009 m/s，松油右转 30 步、左打 48 步、回正 60 步，随后全刹。原版方向回正半秒时车头仍偏约 6.6°，随刹车放大至 38.29°，总横移 12.37 米。测试放宽平路边界以单独观察车身，不模拟墙面救援。轮胎后轴载荷在制动中变轻，原固定分配仍向后轮施加 36.5% 制动力，轮胎纵向达到极限后无法同时提供足够侧向力。单独按载荷调整制动力已把最大偏角降至 6.60°。三份候选均将前轮制动比例限制在 63.5–76.5% 内，只根据车身运动反馈抑制过量旋转。

| 候选 | 119 km/h 最大偏角 | 短线零撞 / 288 | 长线零撞 / 48 | 长线平均快速反打 | 独立按键零撞 / 192 |
| --- | ---: | ---: | ---: | ---: | ---: |
| base 现版 | 38.29° | 153 | 23 | 106.8 | 34 |
| release25 松舵后抑制多余横摆 | 5.45° | 253 | 37 | 117.6 | 151 |
| trim30 侧滑越大阻尼越重 | 4.95° | 253 | 35 | 114.1 | 150 |
| yaw10 高速持续加阻尼 | 5.46° | 238 | 35 | 98.9 | 139 |

- release25 在驾驶员已打足转向时最少干预，EchoPilot 中速 76.03 秒和高风险 70.53 秒都与原车一致，长线零撞和独立按键零撞最多。代价是模拟驾驶员在长线修方向更频繁。快速反打指两次相反方向有效输入在 0.6 秒内接连发生。此统计无法直接衡量真人舒适度。
- trim30 的长线总撞数最低，154 次，release25 为 169 次，原车为 1,013 次。trim30 也更强地压制主动侧滑。yaw10 持续加阻尼，短线零撞稍少，但快速反打次数最低。三份候选在常规连续轴短线 96 场与东坡 48 场均零撞，原车分别撞 4、38 次。满油硬冲仍会撞墙，新的转向不读取曲率或车道位置。
- 本地既有开源对照 [ArcadeVehicle](../../Reuse/Vehicle/SOURCES.md) 的转动稳定力矩启发了 eb40-gyro 单项试验。车轮碰撞器与上游脚本均未纳入候选。相同 64.15 km/h 反打脚本复现本车起效 66.67 ms，反向 108.33 ms，最大横偏 2.086 米。三份候选的两个时间都保持一致。旧 Unity 隔离实验中 ArcadeR24 横偏 1.783 米、反向 125 ms，完整条件见 Evidence/Reuse/Vehicle/report-04.txt。仅借鉴动态阻尼的 eb40-gyro 在本轮 288 场短线撞 279 次，release25 撞 114 次。时间为车头转过 0.1°和开始反向的物理步，与屏幕显示、网络时延无关。

## 已有证据与 AGY 下一步

项目根目录执行 `python3 Tests/Challenge/Drive/summary.py grid gridB review-`，读取 Evidence/Challenge/Drive 的已跑数据并核对差异文件。每种版本在 grid 或 gridB 各 1,152 场，均完赛。表中短线为 street 与 card 两种规则的数字键，长线为 card 数字键。street 的弯速判断来自近处路形，最后两弯采用路牌。card 也给短线前八弯提供东坡同位置的建议速度，属于额外提示试验。按键间隔为 100、133、167 毫秒，延迟为 0、67、117、167 毫秒，预瞄时间 0.52–0.82 秒。连续轴每 33–100 毫秒更新并限制输入变化速度。

独立按键复用了 Tests/Driving/Keys 的 Brake、Quick 策略和 96 个全新随机种子。原车与三个候选全部通过原有 140 项回归和各 2,048 组随机压力。release25 100 km/h 平路刹停距离由 38.77 缩短至 37.24 米，压力试验持续给油后低速最久 2.133 秒。尚未跑候选的独立应用、真机和真人输入。改动力学将使旧的精确输入回放偏离，保留旧构建和原车回放，比较新旧版应用时用相同操作策略，按车体版本区分记录。

建议 AGY 在隔离副本里仅换一份候选，先验证 64 与 119 km/h 反打，再试 754 米收紧长弯、1,252 米左弯接右回头弯、东坡连续发卡。请看驾驶员是否忙于修正、松油是否仍能顺势转入、刹停是否跑偏。不要复制 .work 的试验生成文件到 Assets。以下复测命令使用新标签。

```sh
python3 Tests/Challenge/Drive/run.py grid-new base,eb40,eb40-gyro,eb40-yaw10-damp6 pulse laps all long
python3 Tests/Challenge/Drive/run.py gridB-new eb40-release25-damp6,eb40-trim30-damp10 pulse laps all long
for v in base eb40-release25-damp6 eb40-trim30-damp10 eb40-yaw10-damp6
do
  python3 Tests/Challenge/Drive/run.py review-new-$v $v pulse keys regress stress
done
python3 Tests/Challenge/Drive/summary.py grid-new gridB-new review-new-
```
