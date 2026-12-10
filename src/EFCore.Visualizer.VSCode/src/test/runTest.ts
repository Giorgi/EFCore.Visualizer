import * as cp from 'child_process';
import * as fs from 'fs';
import * as path from 'path';
import { downloadAndUnzipVSCode, resolveCliArgsFromVSCodeExecutablePath, runTests } from '@vscode/test-electron';

/**
 * The C# extension that provides the `coreclr` debug type. By default Microsoft's, with vsdbg. With
 * EFCORE_VISUALIZER_TEST_DEBUGGER=netcoredbg, the open-source one VS Code forks use (Cursor, VSCodium, ...), with
 * netcoredbg. It's on Open VSX only, not on the Visual Studio Marketplace, so its VSIX for this platform is downloaded.
 */
const DEBUGGER = process.env.EFCORE_VISUALIZER_TEST_DEBUGGER ?? 'vsdbg';
const NETCOREDBG_EXTENSION = 'muhammad-sammy/csharp';

async function downloadNetcoredbgExtension(folder: string): Promise<string> {
  const platform = `${process.platform}-${process.arch}`; // Open VSX names its platforms as Node does: win32-x64, linux-x64, ...
  const response = await fetch(`https://open-vsx.org/api/${NETCOREDBG_EXTENSION}/${platform}/latest`);
  if (!response.ok) {
    throw new Error(`No ${NETCOREDBG_EXTENSION} for ${platform} on Open VSX (HTTP ${response.status})`);
  }
  const { version, files } = (await response.json()) as { version: string; files: { download: string } };
  const vsix = path.join(folder, `${NETCOREDBG_EXTENSION.replace('/', '.')}-${version}@${platform}.vsix`);
  if (!fs.existsSync(vsix)) {
    console.log(`Downloading ${NETCOREDBG_EXTENSION} ${version} (${platform}) from Open VSX`);
    const download = await fetch(files.download);
    if (!download.ok) {
      throw new Error(`Failed to download ${files.download} (HTTP ${download.status})`);
    }
    fs.mkdirSync(folder, { recursive: true });
    fs.writeFileSync(vsix, Buffer.from(await download.arrayBuffer()));
  }
  return vsix;
}

async function main(): Promise<void> {
  const extensionDevelopmentPath = path.resolve(__dirname, '../..');
  const extensionTestsPath = path.resolve(__dirname, './suite/index');
  const workspace = path.resolve(extensionDevelopmentPath, '../../samples/SampleApp');
  // VSCODE_VERSION=1.90.0 tests the oldest supported VS Code. Each version gets its own extensions and settings, so
  // it gets the newest C# extension compatible with it, as a user of that version would.
  const version = process.env.VSCODE_VERSION ?? 'stable';
  const suffix = (version === 'stable' ? '' : `-${version}`) + (DEBUGGER === 'vsdbg' ? '' : `-${DEBUGGER}`);
  const userDataDir = path.resolve(extensionDevelopmentPath, `.vscode-test/user-data${suffix}`);
  const extensionsDir = path.resolve(extensionDevelopmentPath, `.vscode-test/extensions${suffix}`);

  const vscodeExecutablePath = await downloadAndUnzipVSCode(version);

  // The real C# extension provides the `coreclr` debug type.
  let csharp: string;
  if (DEBUGGER === 'vsdbg') {
    csharp = 'ms-dotnettools.csharp';
  } else if (DEBUGGER === 'netcoredbg') {
    csharp = await downloadNetcoredbgExtension(path.resolve(extensionDevelopmentPath, '.vscode-test/open-vsx'));
  } else {
    throw new Error(`Unknown EFCORE_VISUALIZER_TEST_DEBUGGER ${DEBUGGER}: vsdbg or netcoredbg`);
  }
  const [cli, ...cliArgs] = resolveCliArgsFromVSCodeExecutablePath(vscodeExecutablePath);
  const install = cp.spawnSync(
    cli,
    [...cliArgs, '--extensions-dir', extensionsDir, '--user-data-dir', userDataDir, '--install-extension', csharp, '--force'],
    { encoding: 'utf-8', stdio: 'inherit', shell: process.platform === 'win32' },
  );
  if (install.status !== 0) {
    throw new Error(`Failed to install ${csharp} (exit ${install.status})`);
  }

  // The database tests take screenshots of VS Code: open it maximized, without the chat in the secondary side bar,
  // so the plan gets the space.
  if (process.env.EFCORE_VISUALIZER_TEST_DATABASE) {
    fs.mkdirSync(path.join(userDataDir, 'User'), { recursive: true });
    const settings = {
      'window.newWindowDimensions': 'maximized',
      'workbench.secondarySideBar.defaultVisibility': 'hidden',
      'chat.disableAIFeatures': true,
    };
    fs.writeFileSync(path.join(userDataDir, 'User', 'settings.json'), JSON.stringify(settings));
  }

  await runTests({
    vscodeExecutablePath,
    extensionDevelopmentPath,
    extensionTestsPath,
    launchArgs: [
      workspace,
      '--extensions-dir', extensionsDir,
      '--user-data-dir', userDataDir,
      '--disable-workspace-trust',
      '--skip-welcome',
      '--skip-release-notes',
      ...(process.platform === 'linux' && process.getuid?.() === 0 ? ['--no-sandbox'] : []),
    ],
    extensionTestsEnv: { EFCORE_VISUALIZER_TEST_WORKSPACE: workspace, EFCORE_VISUALIZER_TEST_DEBUGGER: DEBUGGER },
  });
}

main().catch((err) => {
  console.error('Failed to run tests:', err);
  process.exit(1);
});
