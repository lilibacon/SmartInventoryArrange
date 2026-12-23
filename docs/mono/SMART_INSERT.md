# 自动腾位维护地图

原生能接收就先让原生处理；只有实际接手的续处理才可以移动已有物品。入口在 [SmartInsertController.Mono.cs](../../mono/src/SmartInventoryArrange.Mono/Adapters/SmartInsertController.Mono.cs)；隐藏页和关闭的设施是否合格看 [ClosedInsertScope.Mono.cs](../../mono/src/SmartInventoryArrange.Mono/Adapters/ClosedInsertScope.Mono.cs)。失败仍保留来源；支持哪种转移与撤销看原版准入和对应事务，不凭界面名称猜。

生命周期、拖动epoch、原实例、数量、形状、温度状态、原生接收规则、原生占格冲突与提交后全量校验不得移除；失败恢复原实例和数量并验证回滚。协程提交前的paint yield后必须再验证。旧worker和取消回调不能清除新pending或反馈token。后台线程只持有纯数据。

原版合法姿态和固定物保护不变。不要按名称或形状猜枪械。验证入口见 [SmartInsertSafety](../../mono/tests/MonoContract/MonoContract.SmartInsertSafety/)、[SmartInsertCancellation](../../mono/tests/MonoContract/MonoContract.SmartInsertCancellation/)、[ClosedInsertSafety](../../mono/tests/MonoContract/MonoContract.ClosedInsertSafety/) 和 [FacilityInsertSafety](../../mono/tests/MonoContract/MonoContract.FacilityInsertSafety/)。所有API替身测试是离线契约，不是Unity场景验收。

## 转移内容核验

以原始内容为基准，不要求临时计价和所有派生状态逐字段相等。仅对转移根四类原生违禁品加价变化核对方向、柜台边界、等级和隔离原型 FactoryMatches，缺成员严格拒绝差异。不恢复交易树提前让行或 IdleExit。原生准入、实例、数量、结构、姿态和槽位复核不变。

已知可取出的机器产出网格可选页，来源资格与整理资格分开判断。不登记玩家撤销，仍须内部回滚。
