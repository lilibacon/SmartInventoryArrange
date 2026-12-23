# 候选、审核、发布和回读

状态索引：干净构建 B → 审核 R（H=R）与回执 A → 候选提交 C → 独占授权 U → [上传前检查](../../mono/tools/check_handoff.py) → [唯一派发](../../mono/tools/workshop_upload.py) → 独立回读 → 已发布提交 P → 指针另交。完整要求见下文。

交审记录源码、树、版本、[账本](../../mono/packaging/versions.json)、四文件与 ZIP 散列、运行时、样本、冷热口径、通过与失败、原生双通道、正式及预热 IL、原样回退方法。按[构建与验证](BUILD_TEST.md)分列替身、嵌入式 Mono、离线渲染与实机。D09 变更须先逐项明批、独立提交并附反证；approvedTests 不代替 D09。未批准不登记候选。

仓库中的自动化只证明它实际执行的步骤。通过测试不等于获准发布。

## 新工坊版本的派发边界

- 在所有发布克隆中用本地 Git 配置 `sia.dispatchRoot` 指向同一仓库外持久目录，预先由维护者放置唯一的 `store.id`（至少 16 字节，永不轮换或删除）。只读计算 `workshop_upload.store_digest`；无法访问同一状态库时不签发、不提交。不得在另一个目录初始化副本绕过认领。
- 从干净的构建提交 B 生成原包。审核回执 A 在仓库外，字段为 `receiptVersion=2`、`approved=true`、`channel=steam-workshop`、`workshopItemId`（字符串）、`version`、`buildCommit`、`sourceCommit`（R）、`reviewHead`（H=R）、`reviewLedgerBlob`、`reviewEvidence`、`dispatchStoreSha256`、`files`、`archiveSha256`、`announcementSha256`、`approvedTests`。使用完整提交和 blob，SHA-256 大写。每一笔批准的普通测试文件变更列 commit/path/status/before/after，无变更也须传空数组；按提交顺序、同提交按 Git 路径顺序。使用 [逐提交检查](../../mono/tools/release_history.py)，不接受合并、先改后还、未批准测试或生产差异。版本文件仅允许顶层反馈字符串变化。前版账本收尾必须先于签发。
- 收到批准后用账本工具 append 追加本次 candidate，单独提交 C。用 `check_handoff.py authorize` 签发 A 同目录下的独占派发授权 `dispatch-authorization.json`，再用 `pre-upload`；两者都提供 --package、--approval、--source、--content、--notice、--target。授权绑定原始 A、C、事件位置与内容、账本及最终载荷摘要。不可在派发时临时生成、替换或缺省。
- 公告严格 UTF-8、无 BOM，仅可打印字符与 LF；直双引号、反斜杠、CR、制表/控制等均拒绝，改字须重新审核。统一入口准备前后核两遍，只给提交适配器传已检查的 VDF 字节，按原字节写入，不再拼接命令。适配器成功返回 accepted=true、manifest（数字字符串）；失败、无明确回执、进程退出都保留认领，禁止再次派发。共享 claim 和本地旧标记在外部调用前排他落盘。只读核实并报作者处理任何不确定结果。
- 从空缓存独立下载，保存原有四文件回读回执并显式记录 freshDownload=true；--output 传该回执，--content 传新下载目录，--notice 传公开说明原文，结合 --approval、--package 运行 `check_handoff.py verify-readback`。它只核实，不上传。公告截断、未公开、清单或文件不符只留观察，不晋升；成功另存 verified 后，账本工具再 append --published-readback 引用同一回执。只提交一条 published，紧接着用 verify-published --approval 和 --package 复核 P 的单笔差量；更新发布指针和待办另行处理。旧证据只读，不能当成新授权。

## 执行顺序与停止条件

1. 前版账本收尾，B 为干净构建，R 为审核提交，H=R。明确批准后才可按指定范围快进 main；只晋升同一原 ZIP，不重编、不重压。前版备份及隔离恢复证明不等于实际回退许可。A 前定稿中文和正式英俄译文，三语顺序固定，纯文本 UTF-8 无 BOM，仅可打印字符及 LF；拒绝直双引号、反斜杠、CR、TAB 和控制字符，不尝试转义绕过。改字重审。
2. 字段与绑定以上文“新工坊版本的派发边界”为准。A v2 绑定原包、四文件、公告、目标、B/R/H、审核账本与证据、共享状态库摘要。B→R 逐提交核对，生产和打包不变；除顶层 userRuntimeFeedback 字符串外，仅允许按顺序逐项批准的普通测试路径和完整 blob，无差异传空数组。不得合并或先改后还。共享状态库及唯一 store.id 永久保留，不另建、不轮换、不清认领。
3. 作者明确批准后才追加 candidate 并单独提交 **C**。独占 **U** 绑定 A 原始字节、C、事件和载荷；保留 repo_guard、环境、dev、versions、package、candidate、pre-upload 完整检查。正式检查任一失败立即原地停，记录脱敏命令、退出码、证据、当前状态和未做步骤；**不重试、不修、不回滚、不重传**。仅确证进程未启动或自写无副作用的纯查询/打印笔误，且不属于正式检查失败，才可注明后纠正一次。不确定就停。
4. 只允许 dispatch_once 单次派发；外部调用前共享 claim 与本地标记均已排他落盘。只传已审原字节，保存 accepted 和 manifest。无回执、超时、未知或待审都不补发。旧授权、锁、目录和历史上传脚本不得复用绕过。
5. **独立读回**：成功时刻起实等至少 **5 分钟**；同一授权账号、新空目录和专用空缓存下载一次。仅仍为旧清单时再实等至少 **20 分钟**，再换全新空目录和缓存做最后一次；仍旧或其他失败即停。仅授权的只读公告请求遇 HTTP 429 时，每次至少 **10 分钟**，最多追加 **3 次**。记录真实等待和次数，不扩展到下载、派发或其他检查。
6. 核派发清单、四文件集合及逐字节、公开三语公告全文；缓存、暂存目录或退出 0 不算。保存 freshDownload=true 回执，verify-readback 成功另存 verified，才可单独追加并提交 published **P**，立即 verify-published。指针另交，再核版本、身份与门禁。推送另批，仅获批 main 普通快进，推后核远端、本地跟踪及本地 main 完整 ID 与可见性。GitHub Release、页面、安装、远端恢复均另批。

使用 [workshop_versions.py](../../mono/tools/workshop_versions.py) 追加记录，不覆盖历史，同号不同工件不得发布。备份线上版，隔离恢复核对四文件，不强杀游戏。常规工坊发布仅更新批准的内容及公告，不动介绍、预览、语言槽和可见性。GitHub Release 如另获批准，使用同一审核 ZIP，复核 refs、Release 和重新下载附件的 SHA-256。私有证据、配置及日志不入仓。
