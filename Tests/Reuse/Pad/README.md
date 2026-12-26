# 手机组件对照

**本作保留原生体感与网页触控。** 在工程根目录先运行 `Tests/Phone/prepare.sh`，再运行 `Tests/Reuse/Pad/run`。测试使用项目暂存区的 npm 包、TypeScript、.NET 10 和两个公开仓库的指定文件。首次需要下载公开依赖。脚本仅将本机模拟姿态通过匿名管道传给原版 C# 客户端核心，不运行 Unity、外部中转服务或真实相机。细节见本地 [审查记录](../../../Evidence/Reuse/Pad/review.md)。

|对象|本机验证|判断|
|---|---|---|
|[Phone Wand 0.10.0](https://github.com/wildwinter/phone-wand/tree/d75f65212681da26b251bf60a3cf71b802671607) · [MIT，2026 wildwinter](https://github.com/wildwinter/phone-wand/blob/d75f65212681da26b251bf60a3cf71b802671607/LICENSE)|核对归档及 93 个源码和文档文件，原 TS 会话到 Unity 包的无引擎 C# 核心。默认与短超时配置分别使用双横握、246 个合成姿态、两次回正和按压。最大重建误差转向 0.00095°、俯仰 0.00100°。|[默认静默阈值](https://github.com/wildwinter/phone-wand/blob/d75f65212681da26b251bf60a3cf71b802671607/packages/relay/src/session.ts#L505-L522) 在模拟 500 ms 时仍按住，501 ms 才释放，改参数 220 ms 后在 221 ms 释放。实际调度可能更晚。下一帧姿态自动激活，还要另加回正锁。[自签名警告](https://github.com/wildwinter/phone-wand/blob/d75f65212681da26b251bf60a3cf71b802671607/docs/phones.md) 与默认全部地址监听不符合当前配对需求。|
|[Peak Panic](https://github.com/agi23-g8/peak-panic/tree/ce7a66b1abf86fdc9f1b1123cd2b5f3a5e96dfeb) · [MIT，2023 agi23-g8](https://github.com/agi23-g8/peak-panic/blob/ce7a66b1abf86fdc9f1b1123cd2b5f3a5e96dfeb/LICENSE)|只审查 README、许可和 6 个手机交互脚本，每个文件核对 Git blob。未运行原项目或读取原场景。|参考手机与大屏分工。[扫码后还要填名字和房间码](https://github.com/agi23-g8/peak-panic/blob/ce7a66b1abf86fdc9f1b1123cd2b5f3a5e96dfeb/Assets/Scripts/UI/ClientUIManager.cs#L68-L101)，脚本记录这些信息，并使用 [Unity Relay](https://github.com/agi23-g8/peak-panic/blob/ce7a66b1abf86fdc9f1b1123cd2b5f3a5e96dfeb/Assets/Scripts/Networking/RelayManager.cs)。本作不引入这些依赖。|

上述数据只说明虚拟输入的功能差异。未取得真实 iPhone 配对或延迟结果。两个项目中的脚本、地图、角色、贴图、字体或声音均未带入游戏。
