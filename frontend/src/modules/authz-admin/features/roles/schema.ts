import { z } from 'zod';
import type { ErrorCodeMap } from '@shared/api/problemDetails';

/** Same rules as the Authorization Role aggregate. Messages are i18n keys in the `authz-admin` namespace. */
export const roleFormSchema = z.object({
  name: z.string().trim().min(1, 'roles.validation.nameRequired').max(100, 'roles.validation.nameTooLong'),
  description: z.string().trim().max(500, 'roles.validation.descriptionTooLong'),
  permissions: z.array(z.string()),
});

export type RoleFormValues = z.infer<typeof roleFormSchema>;

export const emptyRoleForm: RoleFormValues = { name: '', description: '', permissions: [] };

/** Server error codes → translated field messages. */
export const roleErrorCodes: ErrorCodeMap = {
  'role.name_required': ['name', 'roles.validation.nameRequired'],
  'role.name_too_long': ['name', 'roles.validation.nameTooLong'],
  'role.name_already_used': ['name', 'roles.validation.nameTaken'],
  'role.description_too_long': ['description', 'roles.validation.descriptionTooLong'],
  'role.permission_unknown': ['permissions', 'roles.validation.permissionUnknown'],
  'role.system_read_only': ['', 'roles.validation.systemRole'],
};
