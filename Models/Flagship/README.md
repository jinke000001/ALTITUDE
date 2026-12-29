# 折云山 · 载具源文件

2026-12-29 在本项目的 Windows 资产制作窗口用 Blender 5.3 生成。Mac 只导入 FBX、运行游戏并检查交付。两份 .blend 和两份 FBX 与局域网直传原件逐字节相同。脚本、说明和检查报告以 UTF-8、LF 保存。各目录的 README 记录 Windows 复建方法。复建使用新输出目录，保留交付版本。

| 载具 | 可编辑文件 | 游戏资源，相对于 Assets/Altitude/Resources | 交付包 SHA-256 |
| --- | --- | --- | --- |
| 岚脊 R2 | R2/R2.blend | Models/R2.fbx | ef61be6586c27a7d7ee2b6019a75c5b03cda1bbb51d322d92c0fea820f05cc79 |
| 岚隼 | Falcon/Lansun.blend | Actors/Falcon.fbx | 6c1f9087b9d2a164fb9163c4501f9b39c9842a5cf812d8d6e5cce5ac8452d517 |

Mac 原始交付位于 `Evidence/Flagship/154/win-delivery/`。R2 用 r2.zip，岚隼用 scout.zip。若需复查，在新目录放入 zip 与同名 json 回执，从仓库根目录执行 `python3 -B Tools/Review/verify_model.py <新目录>/<名称>.zip`。已存在的解包目录会被拒绝。包内 previews 仅为 Blender 预览。独立游戏截图在相应版本的 Evidence 目录。
