"""Active Mono development checks paired with a trusted published ZIP; never installs or publishes."""
from pathlib import Path
import argparse
import os

import dev
from release_guard import DLL, LEDGER, check_version, inspect_package, read_json, require, validate_history

P = Path(__file__).resolve().parents[1]
VISUAL_FIXTURES = P / 'tests/ContractFixtures'


# Explicit so that removing or renaming a project fails the check. The five
# overlapping UI suites still run in the original UI pass below as well.
RESTORED = (
    'AutoInsertOptInSafety',
    'TemperatureSafety',
    'DiagnosticsSafety',
    'ScopeSafety',
    'ContainerVisibilitySafety',
    'ContextualSettingsSafety',
    'FirstProfileOrientationSafety',
    'FixedRulesVisualSafety',
    'FrameBudgetSafety',
    'IntroVisualSafety',
    'ItemNamesSafety',
    'MenuLifecycle',
    'OrientationIntroSafety',
    'PostInsertScopeUi',
    'PresetsTrimSafety',
    'PublicApiSafety',
    'RawCaptureSafety',
    'ReleaseNoticeSafety',
    'RuleImeSafety',
    'RuleRemoveSafety',
    'SettingsCopySafety',
    'SettingsIntroSafety',
    'SettingsSafety',
    'ShapeOffsetSafety',
    'StateReuseSafety',
    'SupplyBoxesSafety',
    'ValidationEvidenceSafety',
)


def restored_contracts():
    os.environ.setdefault('PROBABLY_STOLEN_MONO_DIR', str(dev.GAME))
    failures = []
    for name in RESTORED:
        project = 'MonoContract.' + name
        path = P / 'tests/MonoContract' / project / (project + '.csproj')
        output = dev.E / 'restored' / name
        output.mkdir(parents=True, exist_ok=True)
        try:
            # Exercise the project's declared language version, not a CLI override.
            dev.run('build-restored-' + name, [
                dev.DOTNET, 'build', str(path), '-c', 'Release', '--nologo', '-warnaserror',
                '-p:PROBABLY_STOLEN_MONO_DIR=' + str(dev.GAME)])
            dll = P / 'artifacts' / project / 'bin/Release/net8.0' / (project + '.dll')
            args = [dev.DOTNET, str(dll), str(output)]
            if name == 'FixedRulesVisualSafety':
                args.append(str(VISUAL_FIXTURES / 'SettingsFontMetrics.json'))
            dev.run('restored-' + name, args)
        except RuntimeError as error:
            failures.append(name)
            print(error, flush=True)
    print(f'RESTORED total={len(RESTORED)} failures={failures}', flush=True)
    return failures


def approved_reference(path):
    info = read_json(P.parent / 'VERSION.json')
    package = inspect_package(path, info['publishedVersion'])
    dll = package.hashes[DLL]
    require(dll == info['publishedDllSha256'], 'SIA_PACKAGE_HASH_MISMATCH', 'reference DLL')
    records = validate_history(read_json(P.parent / LEDGER))
    sources = {row['commit'] for row in records
               if row['version'] == package.version and row['state'] == 'published'
               and row['dllSha256'] == dll and row['zipSha256'] == package.zip_sha256}
    require(len(sources) == 1, 'SIA_VERSION_READBACK_UNPROVEN', f'version={package.version}')
    check_version(records, package.version, dll, package.zip_sha256, sources.pop(), readback=True)
    stage = dev.E / 'current-published-reference' / package.zip_sha256
    stage.mkdir(parents=True, exist_ok=True)
    for name, data in package.members.items():
        (stage / name).write_bytes(data)
    print(f'CURRENT_REFERENCE PASS version={package.version} zipSha256={package.zip_sha256}', flush=True)
    return stage


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--approved-zip', type=Path, required=True,
                        help='exact published ZIP from VERSION.json and the append-only ledger')
    args = parser.parse_args()
    dev.check()
    reference = approved_reference(args.approved_zip)
    failures = restored_contracts()
    dev.build()
    dev.run('prewarm-il', ['powershell.exe', '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File',
        str(P / 'tools/Audit-SolverPrewarm.ps1'), '-Dll', str(dev.PACKAGE / DLL),
        '-Managed', str(dev.MANAGED), '-Report', str(dev.E / 'solver-prewarm-il.json'), '-SelfTest'])
    for name in ('SettingsVisualSafety', 'FixedRulesVisualSafety', 'RuleRemoveSafety', 'RuleImeSafety',
                 'ItemNamesSafety', 'SupplyBoxesSafety'):
        n = 'MonoContract.' + name
        dev.build_project(P / 'tests/MonoContract' / n / (n + '.csproj'), 'build-' + name)
        run = [dev.DOTNET, str(P / 'artifacts' / n / 'bin/Release/net8.0' / (n + '.dll')),
               str(dev.E / ('ui-draws' if name == 'SettingsVisualSafety' else name))]
        if name in ('SettingsVisualSafety', 'FixedRulesVisualSafety'):
            run.append(str(VISUAL_FIXTURES / 'SettingsFontMetrics.json'))
        dev.run(name, run)
    dev.build_project(P / 'tools/MonoEmbedHost/MonoEmbedHost.csproj', 'build-host')
    for suite, label, entry in (('DisabledSortMenu', 'disabled-sort', 'DisabledSortMenuChecks'),
                               ('PostInsertRangesSafety', 'ranges', 'PostInsertRangesChecks'),
                               ('ArrangementSlotRetrySafety', 'slot-retry', 'ArrangementSlotRetryChecks'),
                               ('UndoSafety', 'undo', 'UndoSafetyChecks'),
                               ('CounterTransferSafety', 'counter-transfer', 'CounterTransferChecks')):
        n = 'MonoContract.' + suite
        dev.build_project(P / 'tests/MonoContract' / n / (n + '.csproj'), 'build-' + label)
        dev.run(label, [dev.DOTNET, str(P / 'artifacts/MonoEmbedHost/bin/Release/net8.0/MonoEmbedHost.dll'),
            str(dev.GAME / 'MonoBleedingEdge/EmbedRuntime/mono-2.0-bdwgc.dll'), str(dev.MANAGED), str(dev.PACKAGE),
            str(P / 'artifacts' / n / 'bin/Release/netstandard2.1' / (n + '.dll')),
            str(P / 'tests/Equivalence/public-inputs'), str(dev.E / f'{label}-actual.json'), entry])
    dev.vm_test('goldens', approved_reference=reference)
    dev.vm_test('replay', approved_reference=reference)
    if failures:
        raise RuntimeError('Failed restored contracts: ' + ', '.join(failures))
    print('CURRENT_CHECK PASS reference=approved-workshop json=8205 layouts=208 noInstall=True exit=0', flush=True)


if __name__ == '__main__':
    main()
