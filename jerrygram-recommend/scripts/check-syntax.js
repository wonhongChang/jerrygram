import { execFileSync } from 'node:child_process';
import { readdirSync } from 'node:fs';
import { join } from 'node:path';

function checkDirectory(directory) {
  for (const entry of readdirSync(directory, { withFileTypes: true })) {
    if (entry.name.startsWith('.') || entry.name === 'node_modules') continue;
    const path = join(directory, entry.name);
    if (entry.isDirectory()) checkDirectory(path);
    if (entry.isFile() && entry.name.endsWith('.js')) {
      execFileSync(process.execPath, ['--check', path], { stdio: 'inherit' });
    }
  }
}

checkDirectory('.');
