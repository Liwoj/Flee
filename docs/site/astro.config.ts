import { defineConfig } from 'astro/config';
import starlight from '@astrojs/starlight';
import { readFileSync, globSync } from 'node:fs';
import Ajv from 'ajv';

const read = (file: string) => JSON.parse(readFileSync(file, 'utf8'));
const validate = new Ajv({ allowUnionTypes: true }).compile(
  read('../examples/schemas/expression-examples.schema.json')
);
const files = globSync('../examples/language/**/*.json');
if (!files.length) throw Error('Missing expression examples');
for (const file of files) {
  if (!validate(read(file))) throw Error(file + JSON.stringify(validate.errors));
}

export default defineConfig({
  site: 'https://liwoj.github.io',
  base: '/Flee',
  integrations: [starlight({
    title: 'FleeNext',
    favicon: '/mark.svg',
    social: [{ icon: 'github', label: 'GitHub', href: 'https://github.com/Liwoj/Flee' }],
    editLink: { baseUrl: 'https://github.com/Liwoj/Flee/edit/master/docs/site/' },
    components: {
      SiteTitle: './src/components/SiteTitle.astro',
      Footer: './src/components/Footer.astro',
    },
    customCss: ['./src/styles.css'],
    sidebar: [
      { label: 'Getting Started', items: ['getting-started/installation', 'getting-started/first-expression'] },
      {
        label: 'Expression Language',
        items: [
          'language/overview', 'language/csharp', 'language/literals', 'language/precedence',
          'language/arithmetic', 'language/comparison', 'language/bits',
          'language/conditional', 'language/conversions', 'language/strings',
          'language/dates', 'language/functions', 'language/collections',
          'language/culture', 'language/settings', 'language/diagnostics',
        ],
      },
      {
        label: 'Developer Guide',
        items: [
          'developer-guide/compilation', 'developer-guide/variables', 'developer-guide/callbacks',
          'developer-guide/imports', 'developer-guide/owners', 'developer-guide/configuration',
          'developer-guide/errors', 'developer-guide/cloning', 'developer-guide/reuse',
          'developer-guide/security',
        ],
      },
      {
        label: 'Calculation Engine',
        items: ['calculation-engine/linked', 'calculation-engine/simple', 'calculation-engine/graph', 'calculation-engine/batches'],
      },
      { label: 'Cookbook', items: [{ autogenerate: { directory: 'cookbook' } }] },
      { label: 'Reference', items: ['reference/options', 'reference/errors', 'reference/runtime'] },
      { label: 'Migration', items: [{ autogenerate: { directory: 'migration' } }] },
    ],
  })],
});
