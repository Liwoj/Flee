import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import Ajv from 'ajv';

const ajv = new Ajv();
const text = { type: 'string', minLength: 1 };
const number = { type: 'number' };
const bool = { type: 'boolean' };
const array = (items, minItems = 1) => ({ type: 'array', items, minItems });
const object = (required, optional = {}) => ({
  type: 'object', additionalProperties: false,
  required: Object.keys(required), properties: { ...required, ...optional },
});
const rows = (required, optional) => array(object(required, optional));
const names = { ...array(text, 0), uniqueItems: true };
const definition = { name: text, formula: text };
const price = { quantity: number, unitPrice: number };
const stored = { step: text, graph: number };

const schemas = {
  'DeveloperGuide/stock-results': rows({ available: number, requested: number, canShip: bool }),
  'DeveloperGuide/assignments': rows({ type: text, value: text, accepted: bool }),
  'DeveloperGuide/cloning': rows({ resource: text, same: text, context: text, expression: text }),
  'DeveloperGuide/errors': rows({ expression: text, compilation: text }, { boxes: number, evaluation: text }),
  'DeveloperGuide/owners': object({
    access: rows({ member: text, declaration: text, standard: text, expanded: text }),
    collisions: rows({ key: text, source: text, expression: text, result: text }),
  }),
  'CalculationEngine/engine-results': object({
    totals: rows(stored, { simple: number }), calls: rows(stored, { simple: number }),
  }),
  'CalculationEngine/graph-results': object({
    refresh: rows({ roots: { anyOf: [names, { type: 'null' }] }, subtotal: number, total: number }),
    nodes: rows({ ...definition, initial: number, updated: number, retained: bool }),
    recovery: rows({ units: number, step: text, subtotal: number, ratio: number }),
  }),
  'CalculationEngine/batch': object({
    definitions: rows({ name: text, expression: text }),
    cases: array({ oneOf: [
      object({ stage: { const: 'Empty batch' }, preserved: bool }),
      object({ stage: text, preserved: bool, name: text, expression: text, error: text }, { reason: text }),
    ] }),
  }),
  'Cookbook/dispatch': object({
    formula: text, examples: rows({ zone: text, weightKg: number, accepted: bool, expectedCalls: number }),
  }),
  'Cookbook/inputs': object({
    formulas: rows({ formula: text, names }),
    branches: rows({ rush: bool, reads: array(text) }),
    objects: rows({ formula: text, names, owner: bool }),
    casing: rows({ formula: text, names, sensitive: bool }),
  }),
  'Cookbook/localization': object({
    formats: rows({ format: text, text, decimalSeparator: text, argumentSeparator: text, membership: bool }),
    amounts: rows({ units: number, amount: number }),
    ambiguous: text, display: rows({ culture: text, text }),
  }),
  'Cookbook/pricing': object({
    rules: rows({ ...definition, amount: number }),
    threshold: rows({ ...price, before: number, percent: number, amount: number }),
    literals: rows({ text, type: text }),
    rounding: rows({ ...price, raw: number, even: number, away: number }),
    invoice: object({ perLine: number, atEnd: number }),
  }),
  'Cookbook/validation': object({
    candidates: rows({ id: text, formula: text }),
    checks: rows({ formula: { type: 'string' }, reason: text }),
    orders: rows({ stock: number, requested: number, expected: bool,
      results: { type: 'object', additionalProperties: { enum: ['true', 'false', 'DivideByZeroException'] } } }),
  }),
};

export function guideData(name) {
  const file = '../examples/csharp/' + name + '.json';
  const data = JSON.parse(readFileSync(file, 'utf8'));
  const validate = ajv.compile(schemas[name]);
  assert(validate(data), file + ': ' + ajv.errorsText(validate.errors));
  return data;
}

export function uniqueKeys(rows, key) {
  const keys = rows.map(row => row[key]);
  assert.equal(new Set(keys).size, keys.length, 'Duplicate ' + key + ' in ' + keys.join(', '));
  return keys;
}
