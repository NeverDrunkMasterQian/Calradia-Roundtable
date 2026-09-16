# Nexus Mods 上传 — 待办清单

**状态**: 🔴 暂不可传（前置条件未满足）

## 卡点（缺一不可）

| # | 前置 | 现状 | 谁来做 |
|---|---|---|---|
| 1 | Nexus Mods 账号 | ❓ 用户**未确认**账号是否存在 | 用户自查 |
| 2 | 浏览器（用于登录取 cookie） | ❌ 本机零浏览器（Chrome/Edge/Firefox 都没装） | 用户装机 |
| 3 | Nexus 登录后的 cookie JSON | ❌ 没有 | 待 1+2 完成后导出来给我 |
| 4 | .NET SDK 6.0+ | ❌ 本机无 dotnet | Buddy（等 cookie 后再装） |
| 5 | `Bannerlord.NexusmodsUploader` CLI 工具 | ❌ 未装 | Buddy（dotnet 装后一条命令） |

## 走法（已确定）

走老 CLI（`Bannerlord.NexusmodsUploader`，2020 BUTR 出品）。
- 优点：无需 Verified 资格、有 cookie 就能用、命令行批处理
- 缺点：**只能更新已有 mod，不能从零创建 mod page**——必须先用网页手工注册 mod 主页
- 工具接受 `NEXUSMODS_COOKIES_JSON` 环境变量，三个 cookie 字段：`member_id` / `pass_hash` / `sid`

## 待用户确认的两件事（不用现在答，下次发 N 站前答就行）

1. **是否有 Nexus 账号**？
   - 有：→ 登录后告知账号名，**并把以下 3 个 cookie 字符串发我**：
     - `member_id` 值
     - `pass_hash` 值
     - `sid` 值
   - 没：→ 先去 nexusmods.com 注册（用 Steam 同款邮箱），回来再继续

2. **是否已 Verified Mod Author**？
   - 是：可以同时走 Upload API（2025+ Open Beta，完美无需 cookie）
   - 否：只走老 CLI（cookie 方式）；不被搜索推荐，但能下载到你的 mod
   - 不确定：直接走老 CLI 即可，无副作用

## 上传前的页面注册（CLI 跑之前必须手动做的）

老 CLI 不能从零创建 mod page。**你（用户）必须先用网页手工建一次 mod 主页**：

1. 登录 nexusmods.com → 点击右上头像 → **My Nexus** → **Add a mod**
2. 游戏搜 `Mount & Blade II: Bannerlord` → 选
3. 类别选 **Gameplay**（mod 涉及战略/AI 决策）或 **Systems**
4. 填：
   - **Mod name**: `Calradia Roundtable`（中文/英文分开两份——Nexus 通常分页，但**同一项目可同名不同语种**）
   - **Short description**: 一句话（英：`A Bannerlord mod introducing Strategic Councils driven by a Triad Index.`）
   - **Version**: `v1.0.0`
   - **Semantic version**: `1.0.0`
   - **Language**: `English` / `Simplified Chinese` 分两个 mod page（先发英译版/或双语版，看你偏好）
5. 提交 → 自动跳到 **Manage files** 页面，**记录下 mod ID**（形如 `8xxx`）

## CLI 上传命令（待所有前置到位后执行）

```bash
# 环境变量（在 Powershell 里设，cookie 不能写进 shell history）
$env:NEXUSMODS_COOKIES_JSON='[
  {"Id":"member_id","Value":"<你 cookie 值>","Domain":".nexusmods.com","Path":"/"},
  {"Id":"pass_hash","Value":"<你 cookie 值>","Domain":".nexusmods.com","Path":"/"},
  {"Id":"sid","Value":"<你 cookie 值>","Domain":".nexusmods.com","Path":"/"}
]'

# 装工具链
dotnet nuget add source -n "BUTR" -Source https://nuget.pkg.github.com/BUTR/index.json -u <github用户> -p <github_token>
dotnet tool install -g Bannerlord.NexusmodsUploader

# 上传（mod-id 替换为你登记后拿到的）
bannerlord_nexusmods_uploader upload \
  -g mountandblade2bannerlord \
  -m <你的 nexus mod id> \
  -n "Calradia Roundtable" \
  -v "v1.0.0" \
  -l true -e true \
  -d "Initial release notes / patch notes" \
  -p "D:\工作文件\05_游戏\国家战略评议会MOD\release\CalradiaRoundtable_v1.0.0.0_20260911.zip"
```

## 注意事项

- **Nexus 上每个文件包 = 一个"版本"**。zip 上传后会变成 `CalradiaRoundtable_v1.0.0.0_20260911.zip` 这个版本条目
- **需要先在 web UI 注册 mod 主页**才能让 CLI 接管
- **预览图**走 web UI 的 **Manage images** 上传（一次最多 5 张）
- **Steam 上传不影响**（Steam 用 `3800890935`，Nexus 用各自的 mod id，两个独立）

## 配套物料

已就绪（无需等账号）：
- `release\CalradiaRoundtable_v1.0.0.0_20260911.zip` 模块包（112KB）
- `release\workshop_previews\` 5 张 JPG 预览图（CN-1..CN-3 + EN-1..EN-2）
- `tools\WorkshopCreate.xml` 双语介绍（可摘出 ItemDescription 段落作为 Nexus 的 description）
- `release-notes\steam_20260913.md` 已发版记录（含中英双语介绍）→ **直接复用其中段即可**
