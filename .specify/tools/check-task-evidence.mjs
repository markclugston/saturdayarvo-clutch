#!/usr/bin/env node
// A task ticked [X] in a feature's tasks.md must have the test files it names (ENG-001).
// Run by the affected-tests selector whenever a tasks.md changes; it fails the change, so a
// task cannot be ticked, and committed, while its named test file does not exist.
import { execFileSync } from 'node:child_process'
import { readFileSync } from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

const TEST_FILE = /(?:Tests?\.cs|\.test\.tsx?|\.spec\.ts|\.test\.mjs)$/

/** The ticked tasks of a tasks.md that name a test file no repository file matches by name. */
export function missingTestFiles(tasksText, repoFiles) {
  const names = new Set(repoFiles.map((file) => path.posix.basename(file)))
  const missing = []
  for (const line of tasksText.split(/\r?\n/)) {
    const task = /^- \[[xX]\] (T\d+)\b(.*)$/.exec(line)
    if (!task) continue
    for (const [, token] of task[2].matchAll(/`([^`]+)`/g)) {
      // Only a path or name that is itself a test file; code or prose in backticks is ignored.
      if (TEST_FILE.test(token) && !/\s/.test(token) && !names.has(path.posix.basename(token))) {
        missing.push({ task: task[1], file: token })
      }
    }
  }
  return missing
}

function main(files) {
  const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..', '..')
  const repoFiles = execFileSync('git', ['ls-files', '-co', '--exclude-standard'], { cwd: root, encoding: 'utf8' })
    .split('\n').filter(Boolean)
  let failed = false
  for (const file of files) {
    for (const { task, file: test } of missingTestFiles(readFileSync(path.join(root, file), 'utf8'), repoFiles)) {
      console.error(`${file}: ${task} is ticked [X] but its test file ${test} does not exist. Write the test, or untick the task.`)
      failed = true
    }
  }
  if (failed) process.exit(1)
  console.log(`Ticked tasks name only test files that exist (${files.length} tasks.md checked).`)
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  main(process.argv.slice(2))
}
