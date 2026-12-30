import { HubConnectionState } from '@microsoft/signalr';
import type { ListenerEffectAPI } from '@reduxjs/toolkit';
import { authApi } from '../auth/authApi';
import { signedOut } from '../auth/authSlice';
import { apiSlice } from '../../services/api';
import type { PriceUpdate } from '../../models/prices/PriceUpdate.model';
import type { AppDispatch, RootState } from '../../store/aurumStore';
import { hubStatusChanged, priceReceived } from './liveSlice';
import type { CreatePriceHub } from './priceHub';

const SYMBOL = 'XAUUSD';
const RETRY_MS = 10_000;

export async function runLiveConnection(
  createPriceHub: CreatePriceHub,
  api: ListenerEffectAPI<RootState, AppDispatch>,
) {
  api.cancelActiveListeners();

  let stopping = false;
  const hub = createPriceHub(() => api.getState().auth.token ?? '');

  const connect = async () => {
    while (!stopping) {
      try {
        api.dispatch(hubStatusChanged('connecting'));
        await hub.start();
        await hub.invoke('Subscribe', SYMBOL);
        api.dispatch(hubStatusChanged('connected'));
        return;
      } catch {
        if (stopping || hub.state !== HubConnectionState.Disconnected) return;
        await api.dispatch(
          authApi.endpoints.getCurrentUser.initiate(undefined, { subscribe: false, forceRefetch: true }),
        );
        await api.delay(RETRY_MS).catch(() => undefined);
      }
    }
  };

  hub.on('PriceUpdated', (update: PriceUpdate) => {
    api.dispatch(priceReceived(update));
    api.dispatch(apiSlice.util.invalidateTags(['PriceEvent']));
  });
  hub.on('ExplanationReady', () => api.dispatch(apiSlice.util.invalidateTags(['Explanation'])));
  hub.onreconnecting(() => api.dispatch(hubStatusChanged('reconnecting')));
  hub.onreconnected(() => {
    hub.invoke('Subscribe', SYMBOL).then(
      () => api.dispatch(hubStatusChanged('connected')),
      () => undefined,
    );
  });
  hub.onclose(() => {
    if (!stopping) void connect();
  });

  void connect();
  try {
    await api.take(signedOut.match);
  } finally {
    stopping = true;
    await hub.stop();
  }
}
