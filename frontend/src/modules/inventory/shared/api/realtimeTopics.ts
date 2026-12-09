/**
 * Realtime topics of the Inventory service (same strings as `InventoryRealtimeTopics` in Inventory.Api). Use with
 * `useRealtimeTopic` next to the query the topic keeps current.
 */
export const inventoryRealtimeTopics = {
  /** A warehouse was created, updated or deleted (or all were republished). Needs Warehouses.View or .Manage. */
  warehouses: 'inventory.warehouses',
} as const;
