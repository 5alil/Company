/** Same strings as the backend (`Inventory.<Resource>.<Action>`). Show/hide only; the API enforces. */
export const inventoryPermissions = {
  warehouses: {
    view: 'Inventory.Warehouses.View',
    manage: 'Inventory.Warehouses.Manage',
  },
} as const;
