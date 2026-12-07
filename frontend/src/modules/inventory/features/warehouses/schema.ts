import { z } from 'zod';

/** Same rules as the backend Warehouse aggregate. Messages are i18n keys in the `inventory` namespace. */
export const warehouseFormSchema = z.object({
  code: z
    .string()
    .trim()
    .toUpperCase()
    .min(1, 'warehouses.validation.codeRequired')
    .regex(/^[A-Z0-9][A-Z0-9-]{1,19}$/, 'warehouses.validation.codeInvalid'),
  name: z.string().trim().min(1, 'warehouses.validation.nameRequired').max(200, 'warehouses.validation.nameTooLong'),
  location: z.string().trim().min(1, 'warehouses.validation.locationRequired').max(200, 'warehouses.validation.locationTooLong'),
});

export type WarehouseFormValues = z.infer<typeof warehouseFormSchema>;

export const emptyWarehouseForm: WarehouseFormValues = { code: '', name: '', location: '' };
