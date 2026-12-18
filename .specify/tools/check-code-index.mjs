#!/usr/bin/env node
// Keeps .specify/docs/code-index.md usable: every path it gives exists, and every area folder has
// an entry, so plan and implement can find code through the index instead of exploring for it.
// Run by the affected-tests selector whenever the index or a source file changes.
import { execFileSync } from 'node:child_process'
import { existsSync, readFileSync } from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

export const INDEX = '.specify/docs/code-index.md'
// Each folder directly under these is an area that needs an entry in the index.
const AREA_ROOTS = ['src/Clutch.API/Application/', 'src/clutch-web/src/features/']
const EXTENSION = /\.(?:cs|ts|tsx|js|mjs|json|md|ya?ml|ps1|css|html|csproj|props|slnx)$/

/** Problems with the index text, given the repository's files (paths relative to its root). */
export function indexProblems(text, repoFiles) {
  const problems = []
  const roots = new Set(repoFiles.map((file) => file.split('/')[0]))
  const names = new Set(repoFiles.map((file) => path.posix.basename(file)))
  const isFolder = (folder) => repoFiles.some((file) => file.startsWith(folder.endsWith('/') ? folder : `${folder}/`))
  const fullPaths = []

  for (const [, token] of text.matchAll(/`([^`]+)`/g)) {
    if (/\s/.test(token) || token.startsWith('/') || token.startsWith('.') && !token.includes('/')) continue
    if (token.includes('/')) {
      const wild = /[<*]/.test(token)
      // Without an extension, a trailing slash or a wildcard it is a name such as a lint rule.
      if (!wild && !token.endsWith('/') && !EXTENSION.test(token)) continue
      if (!roots.has(token.split('/')[0])) {
        problems.push(`\`${token}\` is not a full path from the repository root`)
        continue
      }
      fullPaths.push(token)
      const exists = wild ? isFolder(token.slice(0, token.search(/[<*]/)).replace(/[^/]*$/, '')) : repoFiles.includes(token) || isFolder(token)
      if (!exists) problems.push(`\`${token}\` does not exist`)
    } else if (EXTENSION.test(token) && !names.has(token)) {
      problems.push(`\`${token}\` matches no file`)
    }
  }

  const areas = new Set()
  for (const file of repoFiles) {
    const root = AREA_ROOTS.find((each) => file.startsWith(each))
    const rest = root && file.slice(root.length)
    if (rest?.includes('/')) areas.add(`${root}${rest.split('/')[0]}/`)
  }
  for (const area of [...areas].sort()) {
    if (!fullPaths.some((each) => each.startsWith(area))) problems.push(`area ${area} has no entry in the code index`)
  }
  return problems
}

function main() {
  const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..', '..')
  const repoFiles = execFileSync('git', ['ls-files', '-co', '--exclude-standard'], { cwd: root, encoding: 'utf8' })
    .split('\n').filter((file) => file && existsSync(path.join(root, file)))
  const problems = indexProblems(readFileSync(path.join(root, INDEX), 'utf8'), repoFiles)
  for (const problem of problems) console.error(`${INDEX}: ${problem}. Fix the pointer or add a row.`)
  if (problems.length) process.exit(1)
  console.log('Code index: every path exists and every area has an entry.')
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) main()
