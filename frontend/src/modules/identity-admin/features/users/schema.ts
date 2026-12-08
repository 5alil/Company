import { z } from 'zod';
import type { ErrorCodeMap } from '@shared/api/problemDetails';

/**
 * Same rules as the Identity User aggregate. Messages are i18n keys in the `identity-admin` namespace. The password
 * policy (length, character classes) is checked by the server only, which reads it from configuration.
 */

const displayName = z.string().trim().min(1, 'users.validation.displayNameRequired').max(200, 'users.validation.displayNameTooLong');
const email = z.string().trim().min(1, 'users.validation.emailRequired').email('users.validation.emailInvalid');

export const createUserSchema = z.object({
  userName: z
    .string()
    .trim()
    .toLowerCase()
    .min(1, 'users.validation.userNameRequired')
    .regex(/^[a-z0-9][a-z0-9._@-]{2,63}$/, 'users.validation.userNameInvalid'),
  displayName,
  email,
  initialPassword: z.string().min(1, 'users.validation.passwordRequired'),
});

export type CreateUserFormValues = z.infer<typeof createUserSchema>;

export const emptyCreateUserForm: CreateUserFormValues = { userName: '', displayName: '', email: '', initialPassword: '' };

export const editUserSchema = z.object({ displayName, email });

export type EditUserFormValues = z.infer<typeof editUserSchema>;

export const resetPasswordSchema = z.object({ newPassword: z.string().min(1, 'users.validation.passwordRequired') });

export type ResetPasswordFormValues = z.infer<typeof resetPasswordSchema>;

/** Password policy codes from Identity, on the password field of the form that sent it. */
const passwordCodes = (field: string): ErrorCodeMap => ({
  'User.Password.TooShort': [field, 'users.validation.passwordTooShort'],
  'User.Password.TooLong': [field, 'users.validation.passwordTooLong'],
  'User.Password.Uppercase': [field, 'users.validation.passwordUppercase'],
  'User.Password.Lowercase': [field, 'users.validation.passwordLowercase'],
  'User.Password.Digit': [field, 'users.validation.passwordDigit'],
  'User.Password.Symbol': [field, 'users.validation.passwordSymbol'],
});

const profileCodes: ErrorCodeMap = {
  'User.Email.Required': ['email', 'users.validation.emailRequired'],
  'User.Email.Invalid': ['email', 'users.validation.emailInvalid'],
  'User.Email.Taken': ['email', 'users.validation.emailTaken'],
  'User.DisplayName.Required': ['displayName', 'users.validation.displayNameRequired'],
  'User.DisplayName.TooLong': ['displayName', 'users.validation.displayNameTooLong'],
};

/** Server error codes → translated field messages, per form. */
export const userErrorCodes = {
  create: {
    ...profileCodes,
    ...passwordCodes('initialPassword'),
    'User.UserName.Required': ['userName', 'users.validation.userNameRequired'],
    'User.UserName.Invalid': ['userName', 'users.validation.userNameInvalid'],
    'User.UserName.Taken': ['userName', 'users.validation.userNameTaken'],
  },
  edit: profileCodes,
  resetPassword: passwordCodes('newPassword'),
} satisfies Record<string, ErrorCodeMap>;
