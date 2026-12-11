import fs from 'node:fs'
import path from 'node:path'
import { cwd } from 'node:process'

const SCRIPT = '../SopalTraceApp/SopalTrace.Infrastructure/ScriptsSQL/2_Contenu/02_ReferenceData_SopalTraceDB.sql'
const sql = fs.readFileSync(path.resolve(cwd(), SCRIPT), 'utf8')
const bloc = (table) => {
  const debut = sql.indexOf(`INSERT INTO dbo.${table} (`)
  return sql.slice(debut, sql.indexOf(';', debut))
}

/** Codes de la table Droit, dans l'ordre du script d'installation. */
export const CODES_EN_BASE = [...bloc('Droit').matchAll(/\(\s*\d+, '[A-Z_]+', '([A-Z_.]+)'/g)].map(m => m[1])

/** Droits de départ de chaque rôle : { ADMIN: ['…'] } ; l'administrateur les a tous (CROSS JOIN du script). */
export const DROITS_DE_DEPART = [...bloc('RoleDroit').matchAll(/\('([A-Z_]+)', '([A-Z_.]+)'\)/g)]
  .reduce((roles, [, role, droit]) => ({ ...roles, [role]: [...(roles[role] || []), droit] }), { ADMIN: CODES_EN_BASE })
