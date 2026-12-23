# 游戏内兼容性诊断

原生完整环境不会因为同位补丁而停用功能。缺失或变更仅停用依赖该接口/补丁的功能，不修改已保存配置。F6 说明原因和影响，用户可主动复制。复制不读写存档、配置或日志，不自动上传。

先用 CLR 检查本模组已声明的游戏成员，再核对 Harmony。只有明确的游戏成员不符才比较实际版本与已测试版本；不认识的版本或异常仍用原始异常类型报告。只有 Harmony 探测失败且原始 CLR 成员可用时才建议排查库。同一方法的补丁所有者仅供参考，不等于冲突；也不作为识别 Harmony DLL 归属的依据。外部跳过原版和调用栈异常是线索，不是定责；不能因此拦截或修改其它补丁。

如果禁用的是设置窗口自己的输入保护，不强开可点击窗口。设置快捷键应能报告原因，整理和撤销独立。测试版本同步核验 manifest、程序集指纹与适配器的测试版本；入口见 [Test-CompatibilityDiagnostics.ps1](../../mono/tools/Test-CompatibilityDiagnostics.ps1)、[CompatibilitySafety](../../mono/tests/MonoContract/MonoContract.CompatibilitySafety/) 和 [ConflictCluesSafety](../../mono/tests/MonoContract/MonoContract.ConflictCluesSafety/)。

测试借用游戏 Mono 和 Harmony，只变更离线替身的元数据；“实际按钮”指的是生产 IMGUI 绘制与输入分派，在替身中验证。

仅安装找位补丁不让行。本次启动确证实际跳过找位后，仅对同目标种类和已观察来货 ItemId 的相关整组让行，单件不受此规则影响。首次中途接管只按序补交明确暂扣且未写入项，每件至多一次。F6 分列提前、中途和匿名记录；异常栈帧是诊断线索，不是跳过证明，不据此扩大让行或额外收集玩家数据。
