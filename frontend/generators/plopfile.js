/**
 * Code generators. New modules and features are generated, not hand-created.
 *
 *   npm run generate:module -- <module-name>
 *   npm run generate:feature -- <module-name> <feature-name> [page|action]
 *
 * Run without arguments for interactive prompts.
 */
import fs from 'node:fs';
import path from 'node:path';

const SRC = '../src';
const kebab = /^[a-z][a-z0-9]*(-[a-z0-9]+)*$/;
const validateKebab = (value) => kebab.test(value) || 'Use kebab-case: lowercase letters, digits and dashes (e.g. orders-list).';

const listModules = () =>
  fs
    .readdirSync(path.resolve(import.meta.dirname, SRC, 'modules'), { withFileTypes: true })
    .filter((entry) => entry.isDirectory() && fs.existsSync(path.resolve(import.meta.dirname, SRC, 'modules', entry.name, 'index.ts')))
    .map((entry) => entry.name);

/** @param {import('plop').NodePlopAPI} plop */
export default function (plop) {
  plop.setGenerator('module', {
    description: 'Business module: modules/<name>/ with index, routes, nav, permissions, features/, shared/',
    prompts: [{ type: 'input', name: 'name', message: 'Module name (kebab-case, same as the backend module):', validate: validateKebab }],
    actions: [
      {
        type: 'addMany',
        destination: `${SRC}/modules/{{kebabCase name}}`,
        base: 'module/files',
        templateFiles: 'module/files/**/*',
        globOptions: { dot: true },
      },
      { type: 'add', path: `${SRC}/shared/i18n/locales/en/{{kebabCase name}}.json`, templateFile: 'module/locale.en.json.hbs' },
      { type: 'add', path: `${SRC}/shared/i18n/locales/ar/{{kebabCase name}}.json`, templateFile: 'module/locale.ar.json.hbs' },
      {
        type: 'modify',
        path: `${SRC}/app/modules.ts`,
        pattern: /(\/\/ plop:module-imports)/,
        template: "import { {{camelCase name}}Module } from '@modules/{{kebabCase name}}';\n$1",
      },
      {
        type: 'modify',
        path: `${SRC}/app/modules.ts`,
        pattern: /(\s*\/\/ plop:module-list)/,
        template: '\n  {{camelCase name}}Module,$1',
      },
      'Module registered in src/app/modules.ts. Next: npm run generate:feature -- <module> <feature-name>',
    ],
  });

  plop.setGenerator('feature', {
    description: 'Feature (vertical slice) inside a module',
    prompts: [
      { type: 'list', name: 'module', message: 'Module:', choices: listModules() },
      { type: 'input', name: 'name', message: 'Feature name (kebab-case, e.g. orders-list):', validate: validateKebab },
      {
        type: 'list',
        name: 'kind',
        message: 'Kind:',
        choices: [
          { name: 'page   – a routed screen', value: 'page' },
          { name: 'action – a button/dialog used inside other pages', value: 'action' },
        ],
        default: 'page',
      },
    ],
    actions: (answers) => {
      const base = `${SRC}/modules/{{kebabCase module}}/features/{{kebabCase name}}`;
      if (answers.kind === 'action') {
        return [
          { type: 'add', path: `${base}/index.ts`, templateFile: 'feature/action/index.ts.hbs' },
          { type: 'add', path: `${base}/{{pascalCase name}}.tsx`, templateFile: 'feature/action/Action.tsx.hbs' },
          { type: 'add', path: `${base}/api/.gitkeep`, template: '' },
        ];
      }
      return [
        { type: 'add', path: `${base}/index.ts`, templateFile: 'feature/page/index.ts.hbs' },
        { type: 'add', path: `${base}/{{pascalCase name}}Page.tsx`, templateFile: 'feature/page/Page.tsx.hbs' },
        { type: 'add', path: `${base}/{{pascalCase name}}Page.module.scss`, templateFile: 'feature/page/Page.module.scss.hbs' },
        { type: 'add', path: `${base}/components/.gitkeep`, template: '' },
        { type: 'add', path: `${base}/api/.gitkeep`, template: '' },
        { type: 'add', path: `${base}/{{kebabCase name}}.test.tsx`, templateFile: 'feature/page/feature.test.tsx.hbs' },
        {
          type: 'modify',
          path: `${SRC}/modules/{{kebabCase module}}/routes.tsx`,
          pattern: /(\s*\/\/ plop:routes)/,
          templateFile: 'feature/page/route.hbs',
        },
        'Route added before // plop:routes in the module routes.tsx: adjust its path and add handle.permission.',
      ];
    },
  });
}
