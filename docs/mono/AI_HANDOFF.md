# 维护交接

从[维护入口](START_HERE.md)查找文档；红线只认 [AGENTS.md](../../AGENTS.md#红线)。版本、测试能力和发布边界见[构建与验证](BUILD_TEST.md)及[发布流程](PROCESS.md)。

需要判断是否改变玩家原版体验时，按真实原生入口、对应离线合约和同输入对比给证据。不能把兼容异常当作删校验的理由。物品名从当前语言的实际原生名称读取，不猜键或回退硬编码中文。扩展仓库的技术宿主仍按[原保护条件](../../mono/src/SmartInventoryArrange.Mono/Adapters/ExpandedStorageHost.Mono.cs)判断。

接手时先核对工作树、分支、远端提交、版本账本和独立回读；只交接当轮目标、已核事实、证据、未知项和停止点。旧命令只参考参数和副作用，不复用旧授权、路径或发布脚本。正式检查失败立即停；不强推、不重复派发。

调查先看[反馈验收](../../mono/tests/MonoContract/MonoContract.GroupPlacementSafety/FEEDBACK.md)。用匿名场景固定双方祖先、物品实例及状态，区分未接手、原生拒绝、落错页、签收后转运和验证回滚。未复现就明确记录，不自行读取玩家目录、存档或日志。
