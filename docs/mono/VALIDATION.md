# Mono 验证边界

[构建与验证](BUILD_TEST.md)记录现行入口，结果使用实际回执。公开布局与 JSON 用原创合成输入；历史冻结参考见 [frozen](../../mono/frozen/)，不会随新候选覆盖。[VERSION.json](../../VERSION.json) 分别记录源码版、已发 DLL 和历史参考的散列。

对现版改动，优先用对应发布 DLL、相同输入与运行时配对。[发布流程](PROCESS.md)要求把替身、Mono VM、离线渲染和 Unity 实机分开写明。历史 3.17.63 交接报告和旧验证快照可在 [README 的归档](../../README.md#archive)中查阅，不作现版状态。

按[反馈验收](../../mono/tests/MonoContract/MonoContract.GroupPlacementSafety/FEEDBACK.md)分别报告实际处理次数、收货件数与单位、目标页、同种逐票变化和布局差异。冻结输入只读；历史观察不是独立预期。旧逐字段、全收、派生状态断言差异和极限压力超时保留原退出状态、范围及批准依据，不计作通过，不推广例外。新增正式检查失败立即停。
