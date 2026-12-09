import { createContext } from 'react';
import type { RealtimeClient } from './realtimeClient';

/** Filled by app/providers/RealtimeProvider. Null (no realtime) in feature tests and before the provider. */
export const RealtimeContext = createContext<RealtimeClient | null>(null);
