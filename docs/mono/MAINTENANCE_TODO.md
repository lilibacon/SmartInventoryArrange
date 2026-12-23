# 维护待办

- [ ] **核实 DisabledSortMenu 旧合约的 mods-only 保留原位断言。** 原断言：mods-only preserve action applies and retains container pose。在 3.17.69 正式版（工坊清单 4301555393649421150、DLL SHA-256 1D9A9F03FF74AB7846ADECB5AFDF3F220CA473ADAD9A19984177D0C8AA94B13E）上已复现失败。后续分别核对右键菜单的 mods-only 调用、保留物标记和最终姿态，判明是旧布局预期过时，还是有实际行为问题。调查前不改断言、不改金标；3.17.70 未处理这一项。

- [x] **公告字符门禁。** 3.17.84 英文首个直双引号处截断，文件与审核包一致。3.17.85 起[派发入口](../../mono/tools/workshop_upload.py)拒绝危险字符，绑定原字节；见[边界反例](../../mono/tests/ReleaseGuards/test_boundaries.py)与[上传前测试](../../mono/tests/ReleaseGuards/test_pre_upload.py)。执行结果看对应回执，发布后仍核对全文。
- [ ] **下次实际发布再带上「安保物品」别名。** 保留官方「安保用品」和 SECURITY_SUPPLY，单独验证页名开关、同种竞争、单件和整组、柜台及非柜台和全物品名。
- [x] **局部腾位贴同种：评估结束，暂不实施。** 3.17.89 离线几何估算：完全修复 3/44，部分改善 1；93 条从整变散的策略记录未修复。收益不足以改动[局部求解器](../../mono/src/PortedShared/Core/LocalInsertPlanner.cs)及冻结断言。证据相对私有证据根：`solver-study-31789/split.tsv`、同目录 INCREASE.md 和 traces.jsonl；按入口、输入号和类型去重。估算见阶段 A 审核报告，不是新版本实跑。
