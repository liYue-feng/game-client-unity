# R2 集成验收

## 第 1 段：HUD 可读性与新手引导

**第 1 段验证通过的 commit 哈希：`3f6daed559e4b5838a7b5191031306ac153beba6`。** 包含 HUD 合并 `80eb7b3`、引导合并 `e47f8b8`，以及左半屏触控文案和左向攻击测试修复。仅包含本报告和三张关键截图的后续证据提交可一并快进，不包含第 2 段实现。

保留 HUD 宣纸进度条、固定摇杆、左半屏触控和引导接线；删除思源宋体，正文与普通书法使用马善政，大标题使用志莽行书。重建后的马善政子集覆盖 3,633 个码点，包括两边 UI 与 16 步引导文案；EditMode 直接检查字体 Unicode `cmap`，未依靠系统回退字体。

| 验收 | 实际结果 | 本机证据 |
| --- | --- | --- |
| EditMode 全量 | 455 通过，0 失败，0 跳过；UI 字形覆盖通过 | `Logs/Integration/r2-phase1-verified-edit.xml` |
| PlayMode 全量（1920×1080，图形模式） | 135 通过，0 失败，5 个按需跳过；两项战斗校准/诊断、三项真实后端联调 | `Logs/Integration/r2-phase1-verified-play.xml` |
| 左向命中和触控证据定向复跑 | 2/2 通过 | `Logs/Integration/r2-phase1-verified-focused.xml` |
| 独立 5% 概念稿检查 | 41 项通过，0 失败；主角画面高度 29.8%，基准 29.6% | `Logs/Integration/r2-phase1-accept-5pct-report.md` |
| 完美机器人 | 两章 10/10，所有关卡满血，0 次失败 | `Logs/Integration/r2-phase1-campaign-perfect-autoplay.txt` |
| 新档引导 | 16 步，共 17 张 1920×1080 原图（第 2 步分别截键盘和触屏）；图形夹具验证字体与字号 | `Logs/Integration/r2-phase1-onboarding/` |

关键截图目检：

- [左半屏移动](onboarding-shots/02b-move-touch.png)：纸条写明「在左半屏拖动」，不遮挡血/气条、波次、修为条和右下触控键。
- [升级三选一](onboarding-shots/06-first-upgrade.png)：提示放在升级面板标题下方，不遮挡三张选项；背景 HUD 由升级面板自身覆盖。
- [初遇墨兽](onboarding-shots/09-first-boss.png)：提示位于首领血条右下，主角与首领状态、波次和触控按键仍可辨认。

以上三张纸条均为毛笔字，目检无缺字方框；5% 检查使用不带引导遮罩的独立截图。

## 第 2 段：在线成就

客户端代码与测试提交：`eefd850afbe801ecf909b3d4c45c8ba7eac601c1`。联调后端：`8e650a051ad6fec72451569b19f06704b3998ade`。

- 10 项可由服务端判定的成就，按服务端结算和存档的名单展示；回写结算存档时保留服务端余额，不用旧本地余额覆盖。结算确认前客户端不预加点。
- 另外 18 项继续由本地判定，在线只发称号，在成就页用马善政标注「在线仅称号」，不显示领奖按钮。离线成就达成与领取规则不变；在线余额不会覆盖离线余额。
- 联调胜利用例验证：等级 10 的本局奖励 2 点、服务端成就「小有所成」3 点，连击「连珠」不发点。重载后余额仍为 5，成就页分别显示「已到账」和「在线仅称号／已达成」。常规存档不能自行添加成就。

| 验收 | 实际结果 | 本机证据 |
| --- | --- | --- |
| 真实后端联调 | 3/3：存档回读、胜利与成就持久化、落败；协议原始哈希一致，Go 测试、devprobe 和请求序列检查通过，端口 8080/8081 已释放 | `Logs/A4-real-backend-20261206-141655.xml`、`Logs/Integration/r2-phase2-wrapper-final.log` |
| EditMode 全量 | 459 通过，0 失败，0 跳过；新增 4 个在线／离线成就用例通过 | `Logs/Integration/r2-phase2-final-edit.xml` |
| PlayMode 全量（1920×1080，图形模式） | 135 通过，0 失败，5 个按需跳过；三项真实后端用例已单独通过，另两项为难度校准／诊断 | `Logs/Integration/r2-phase2-final-play.xml` |
| 独立 5% 概念稿复验 | 41/41 通过；主角画面高度 29.8%，基准 29.6% | `Logs/Integration/r2-phase2-accept-5pct-report.md` |
| 完美机器人与新档引导复验 | 两章 10/10，全程无失败，各关满血结算；新档 16 步，17 张截图 | `Logs/campaign-perfect-autoplay.txt`、`Logs/Integration/r2-phase2-captures/onboarding-shots/` |
| Pester 协议和资源完整性检查脚本 | 24/24 通过 | `Logs/Integration/r2-phase2-pester.log` |
