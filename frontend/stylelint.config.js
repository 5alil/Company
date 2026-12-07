/**
 * SCSS lint.
 * - RTL: physical left/right properties are forbidden; use logical ones (margin-inline-start, inset-inline-end…).
 * - No hard-coded colors outside styles/_tokens.scss; use var(--color-…).
 */
const physical = [
  /^margin-(left|right)$/,
  /^padding-(left|right)$/,
  /^border-(left|right)(-.*)?$/,
  /^border-(top|bottom)-(left|right)-radius$/,
  /^(left|right)$/,
  /^(min-|max-)?(width|height)$/,
];

/** @type {import('stylelint').Config} */
export default {
  extends: ['stylelint-config-standard-scss'],
  rules: {
    'property-disallowed-list': [physical, { message: (p) => `Use the logical equivalent of "${p}" (RTL support).` }],
    'declaration-property-value-disallowed-list': [
      { '/^(float|clear|text-align)$/': ['left', 'right'] },
      { message: 'Use start/end instead of left/right (RTL support).' },
    ],
    'color-no-hex': true,
    'color-named': 'never',
    'function-disallowed-list': [['rgb', 'rgba', 'hsl', 'hsla'], { message: 'Colors come from design tokens: var(--color-…).' }],
    'selector-class-pattern': ['^[a-z][a-z0-9]*(-[a-z0-9]+)*$', { message: 'Class names are kebab-case (used as camelCase in TSX).' }],
    'keyframes-name-pattern': null,
    'selector-pseudo-class-no-unknown': [true, { ignorePseudoClasses: ['global', 'local'] }],
    'scss/at-mixin-pattern': null,
    'scss/dollar-variable-pattern': null,
    'declaration-no-important': true,
  },
  overrides: [
    {
      files: ['src/shared/styles/_tokens.scss'],
      rules: { 'color-no-hex': null, 'function-disallowed-list': null },
    },
  ],
};
