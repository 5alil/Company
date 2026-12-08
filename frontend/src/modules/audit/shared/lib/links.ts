/** Paths into the audit screens, used by its features (other modules write the history path out: no import). */

/** Link to the history screen of one record: `/audit/history/Sales/Customer/<id>`. */
export const historyPath = (service: string, entityType: string, entityId: string) =>
  `/audit/history/${encodeURIComponent(service)}/${encodeURIComponent(entityType)}/${encodeURIComponent(entityId)}`;

/** Link to the audit log showing everything done in one request. */
export const sameRequestPath = (correlationId: string) => `/audit/log?correlationId=${encodeURIComponent(correlationId)}`;
