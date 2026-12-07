import * as path from 'path';
import * as fs from 'fs';
import Mocha from 'mocha';

export function run(): Promise<void> {
  const mocha = new Mocha({ ui: 'bdd', color: true, timeout: 10 * 60 * 1000 });
  const testsRoot = __dirname;
  // A database test run (EFCORE_VISUALIZER_TEST_DATABASE set) runs only databases.test.js; otherwise it's skipped.
  const only = process.env.EFCORE_VISUALIZER_TEST_DATABASE ? 'databases.test.js' : undefined;
  for (const file of fs.readdirSync(testsRoot)) {
    if (file.endsWith('.test.js') && (!only || file === only)) {
      mocha.addFile(path.join(testsRoot, file));
    }
  }
  return new Promise((resolve, reject) => {
    mocha.run((failures) => (failures > 0 ? reject(new Error(`${failures} tests failed.`)) : resolve()));
  });
}
