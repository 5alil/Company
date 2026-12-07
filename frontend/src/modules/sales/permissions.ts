/** Same strings as the backend (`<Module>.<Resource>.<Action>`). Show/hide only; the API enforces. */
export const salesPermissions = {
  customers: {
    view: 'Sales.Customers.View',
    manage: 'Sales.Customers.Manage',
  },
} as const;
