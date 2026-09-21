# Calradia Roundtable — Release Notes / 发布元数据归档

本目录按发布渠道分别存放各版本的发布元数据、命令模板与人工复盘。
每次发版追加一份 `<渠道>_<YYYYMMDD>.md`，不在此修改已发版的元数据。

## 已发布

- `steam_20260913.md` — Steam 创意工坊，Item ID `3800890935`，**v1.0.0**（首发，新建 Item）
- `steam_20260916.md` — Steam 创意工坊，Item ID `3800890935`，**v1.1.0**（既有 Item 更新；**2026-09-16 上传成功 `Uploading done!`**，坑与未提交项见该文）
- `steam_20260917.md` — Steam 创意工坊，Item ID `3800890935`，**v1.1.0 说明文本更新**（**同版本、DLL 未重建**；`Uploading done!` + 线上核验；**第 4 个坑 `ChangeNotes` 篇幅**与「`Uploading done!` 不是成功判据」见该文）
- `steam_20260921.md` — Steam 创意工坊，Item ID `3800890935`，**v1.2.0 定版**（DLL **505856 B**，提交 `482a35a`；26 条批次收敛；**已上传并线上核验通过**：`time_updated` 2026-09-21 20:02:45 / `file_size` 3303624 / 描述 7804 B。**第 5 个坑「描述体积上限」与第 6 个坑「上传器失败/成功信号都不可单独采信」见该文**）
- `github_20260916.md` — GitHub Releases，**v1.1.0**（新建）+ **v1.0.0**（补建），两版均含模块包附件
- `github_20260921.md` — GitHub Releases，**v1.2.0**（tag `v1.2.0` → `076eef1`，Release `392954920`；正文取自 `CHANGELOG.md` `[1.2.0]` 节并经一次 `PATCH` 同步；**模块包附件已上传**，`digest` 与本地 SHA256 逐位相符）

## 待办

- ✅ **Steam v1.2.0 上传 ＋ 线上核验**：已完成（2026-09-21 20:02:45 生效），核验实测见 `steam_20260921.md`「线上核验（实测）」表。
- ✅ **GitHub v1.2.0 推送 ＋ 建 Release ＋ 传附件**：已完成（`main` → `e3bc79b` → `ec9c5d6`，tag `v1.2.0`，Release `392954920`，附件 `579922411`，见 `github_20260921.md`「上传状态（实测）」）。
- ⬜ **工坊预览图 5 张**：CLI 只支持主封面，需经 Steam **网页 UI** 手动上传（步骤见 `steam_20260913.md`）。
- `nexus_20260913_TODO.md` — Nexus Mods，状态：**账号未确认 / 待解锁**
