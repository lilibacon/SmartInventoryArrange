# 发布操作索引

顺序和证据要求统一见[候选、审核、发布和回读](PROCESS.md)；不要把仓库 CI 的通过当作发布许可。

- [版本账本和追加工具](../../mono/packaging/versions.json) · [账本验证](../../mono/tools/workshop_versions.py)
- [候选门禁](BUILD_TEST.md#校验入口) · [ZIP 成员与批准散列](../../mono/tools/release_guard.py)
- [正式 IL 审计](../../mono/tools/Audit-ReleaseIL.ps1) · [预热 IL 审计](../../mono/tools/Audit-SolverPrewarm.ps1) · [原生 Local / Workshop](../../mono/tools/Test-NativeReleaseScan.ps1)

所有公告在派发前拒绝危险字符，不试转义；派发后均独立回读三语全文与四文件。等待、唯一派发、登记和隔离回退要求以[完整流程](PROCESS.md)为准。
