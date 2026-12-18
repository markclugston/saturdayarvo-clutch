/**
 * Compares two versions of a source file by what they do, for scripts/affected-tests.mjs.
 * Every function errs towards "it changed": a wrong yes costs test time, a wrong no skips a test.
 */
import { createRequire } from 'node:module'

let compiler
/** The web app's TypeScript, or null before `npm ci`: nothing is then narrowed. */
function typescript() {
  if (compiler === undefined) {
    try {
      compiler = createRequire(new URL('../src/clutch-web/package.json', import.meta.url))('typescript')
    } catch {
      compiler = null
    }
  }
  return compiler
}

// Comments that change how a file is built or run.
const DIRECTIVES = /@vitest-[^\n*]*|\/\/\/\s*<reference[^\n]*|[@#]__PURE__|@vite-ignore|@jsx[^\n*]*/g

function parse(text, file) {
  const ts = typescript()
  if (!ts) return null
  const source = ts.createSourceFile(file, text.replaceAll('\r\n', '\n'), ts.ScriptTarget.Latest, true)
  return source.parseDiagnostics.length ? null : source
}

/** The syntax tree with its tokens, without layout or comments. */
function shape(node, source) {
  const ts = typescript()
  if (node.kind === ts.SyntaxKind.JsxText) return `text:${JSON.stringify(node.text)}`
  const children = node.getChildren(source)
    .filter((child) => child.kind < ts.SyntaxKind.FirstJSDocNode || child.kind > ts.SyntaxKind.LastJSDocNode)
  return children.length
    ? `${node.kind}(${children.map((child) => shape(child, source)).join(',')})`
    : `${node.kind}:${JSON.stringify(node.getText(source))}`
}

/** True when the two versions differ only in layout and comments. */
export function sameCode(before, after, file) {
  const old = parse(before, file)
  const now = parse(after, file)
  if (!old || !now) return false
  const directives = (text) => JSON.stringify(text.match(DIRECTIVES) ?? [])
  return directives(before) === directives(after) && shape(old, old) === shape(now, now)
}

function identifiers(node, found = new Set()) {
  if (typescript().isIdentifier(node)) found.add(node.text)
  node.forEachChild((child) => { identifiers(child, found) })
  return found
}

/** A module's top-level names with their code, and the statements that declare no name. */
function outline(source) {
  const ts = typescript()
  const names = new Map()
  const rest = []
  const add = (name, code, uses, exported) => {
    const entry = names.get(name) ?? { code: '', uses: new Set(), exported: false }
    entry.code += code
    uses.forEach((each) => entry.uses.add(each))
    entry.exported ||= exported
    names.set(name, entry)
  }
  for (const statement of source.statements) {
    const code = shape(statement, source)
    const flags = ts.canHaveModifiers(statement) ? ts.getModifiers(statement) ?? [] : []
    const exported = flags.some((flag) => flag.kind === ts.SyntaxKind.ExportKeyword)
    const isDefault = flags.some((flag) => flag.kind === ts.SyntaxKind.DefaultKeyword)
    if (ts.isImportDeclaration(statement) && statement.importClause) {
      const from = statement.moduleSpecifier.text
      const { name, namedBindings } = statement.importClause
      if (name) add(name.text, `${from}:default;`, [], false)
      if (namedBindings && ts.isNamespaceImport(namedBindings)) add(namedBindings.name.text, `${from}:*;`, [], false)
      for (const element of namedBindings?.elements ?? []) {
        add(element.name.text, `${from}:${(element.propertyName ?? element.name).text};`, [], false)
      }
      continue
    }
    const declared = ts.isVariableStatement(statement)
      ? statement.declarationList.declarations.map((each) => each.name).filter(ts.isIdentifier)
      : statement.name && ts.isIdentifier(statement.name) ? [statement.name] : []
    if (declared.length === 0 || isDefault) rest.push({ code, uses: identifiers(statement) })
    else declared.forEach((name) => add(name.text, code, identifiers(statement), exported))
  }
  return { names, rest }
}

/**
 * The exported names whose behaviour a change can alter, or null when it can reach any importer
 * (a side effect, a re-export or a default export changed).
 */
export function changedExports(before, after, file) {
  const old = parse(before, file)
  const now = parse(after, file)
  if (!old || !now) return null
  const [was, is] = [outline(old), outline(now)]
  const unnamed = (module) => JSON.stringify(module.rest.map((each) => each.code))
  if (unnamed(was) !== unnamed(is)) return null
  const all = new Set([...was.names.keys(), ...is.names.keys()])
  const changed = new Set([...all].filter((name) => was.names.get(name)?.code !== is.names.get(name)?.code))
  for (let grew = true; grew;) {
    grew = false
    for (const [name, entry] of is.names) {
      if (changed.has(name) || ![...entry.uses].some((each) => changed.has(each))) continue
      changed.add(name)
      grew = true
    }
  }
  if (is.rest.some((each) => [...each.uses].some((name) => changed.has(name)))) return null
  return new Set([...changed].filter((name) => was.names.get(name)?.exported || is.names.get(name)?.exported))
}

/** True unless every static import of the target names only things that did not change. */
export function importsAny(text, file, names, isTarget) {
  const ts = typescript()
  const source = parse(text, file)
  if (!source) return true
  let found = false
  for (const statement of source.statements) {
    if (!ts.isImportDeclaration(statement) || !isTarget(statement.moduleSpecifier.text)) continue
    found = true
    const clause = statement.importClause
    if (!clause || clause.name || !clause.namedBindings || ts.isNamespaceImport(clause.namedBindings)) return true
    if (clause.namedBindings.elements.some((each) => names.has((each.propertyName ?? each.name).text))) return true
  }
  // No import declaration: it is reached by a re-export or import(), which can use anything.
  return !found
}
