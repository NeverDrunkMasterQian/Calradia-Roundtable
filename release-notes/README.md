# Calradia Roundtable — Release Notes / 发布元数据归档

本目录按发布渠道分别存放各版本的发布元数据、命令模板与人工复盘。
每次发版追加一份 `<渠道>_<YYYYMMDD>.md`，不在此修改已发版的元数据。

## 已发布

- `steam_20260913.md` — Steam 创意工坊，Item ID `3800890935`，**v1.0.0**（首发，新建 Item）
- `steam_20260916.md` — Steam 创意工坊，Item ID `3800890935`，**v1.1.0**（既有 Item 更新；**2026-09-16 上传成功 `Uploading done!`**，坑与未提交项见该文）
- `steam_20260917.md` — Steam 创意工坊，Item ID `3800890935`，**v1.1.0 说明文本更新**（**同版本、DLL 未重建**；`Uploading done!` + 线上核验；**第 4 个坑 `ChangeNotes` 篇幅**与「`Uploading done!` 不是成功判据」见该文）
- `steam_20260921.md` — Steam 创意工坊，Item ID `3800890935`，**v1.2.0 定版**（DLL **508416 B** / 26 条批次收敛；⚠️ **上传与线上核验状态见该文「上传状态」节，本文不作"已上传成功"的证据**）
- `github_20260916.md` — GitHub Releases，**v1.1.0**（新建）+ **v1.0.0**（补建），两版均含模块包附件

## 待办

- ⬜ **Steam v1.2.0 上传 ＋ 线上核验**：配置已备妥（`tools\WorkshopUpdate.xml`，2026-09-21 同版）；执行后按 `steam_20260921.md`「线上核验」表回填（`result` / `visibility` / `time_updated` / 描述字节数）。
- `nexus_20260913_TODO.md` — Nexus Mods，状态：**账号未确认 / 待解锁**
