/** @jest-environment node */
import { HubConnectionState } from '@microsoft/signalr';
import { signedIn, signedOut } from '../auth/authSlice';
import { apiSlice } from '../../services/api';
import { pricesApi } from '../prices/pricesApi';
import { makeStore } from '../../store/aurumStore';
import type { PriceUpdate } from '../../models/prices/PriceUpdate.model';
import type { PriceHub } from './priceHub';

const update: PriceUpdate = {
  symbol: 'XAUUSD',
  quote: null,
  windows: { '1m': null, '5m': null, '15m': null, '1h': null, '4h': null, '1d': null },
};

function fakeHub() {
  const handlers = new Map<string, (arg: unknown) => void>();
  let onReconnected = () => {};
  let onClose = () => {};
  const hub = {
    state: HubConnectionState.Disconnected,
    start: jest.fn(async () => {
      hub.state = HubConnectionState.Connected;
    }),
    stop: jest.fn(async () => {
      hub.state = HubConnectionState.Disconnected;
    }),
    invoke: jest.fn(async () => undefined),
    on: (name: string, handler: (arg: unknown) => void) => handlers.set(name, handler),
    onreconnecting: () => {},
    onreconnected: (handler: () => void) => {
      onReconnected = handler;
    },
    onclose: (handler: () => void) => {
      onClose = handler;
    },
  };
  return {
    hub,
    send: (name: string, arg: unknown) => handlers.get(name)!(arg),
    reconnect: () => onReconnected(),
    close: () => {
      hub.state = HubConnectionState.Disconnected;
      onClose();
    },
  };
}

function setUp() {
  const hubs: ReturnType<typeof fakeHub>[] = [];
  const tokens: (() => string)[] = [];
  const store = makeStore((getToken) => {
    const fake = fakeHub();
    hubs.push(fake);
    tokens.push(getToken);
    return fake.hub as unknown as PriceHub;
  });
  return { store, hubs, tokens };
}

function usersMeAnswers(status: number) {
  globalThis.fetch = jest.fn(
    async () => new Response('{}', { status, headers: { 'Content-Type': 'application/json' } }),
  );
}

const flush = () => new Promise((resolve) => setTimeout(resolve, 0));

beforeEach(() => {
  localStorage.clear();
  jest.useRealTimers();
});

test('opens one connection for a token saved before the page loaded', async () => {
  localStorage.setItem('aurum.token', 'saved-token');
  const { hubs, tokens } = setUp();
  await flush();
  expect(hubs).toHaveLength(1);
  expect(hubs[0].hub.start).toHaveBeenCalledTimes(1);
  expect(tokens[0]()).toBe('saved-token');
});

test('opens no connection without a token', async () => {
  const { hubs } = setUp();
  await flush();
  expect(hubs).toHaveLength(0);
});

test('subscribes to XAUUSD once connected', async () => {
  const { store, hubs } = setUp();
  store.dispatch(signedIn('token-1'));
  await flush();
  expect(hubs[0].hub.invoke).toHaveBeenCalledWith('Subscribe', 'XAUUSD');
  expect(store.getState().live.status).toBe('connected');
});

test('puts each PriceUpdated into the live slice', async () => {
  const { store, hubs } = setUp();
  store.dispatch(signedIn('token-1'));
  await flush();
  hubs[0].send('PriceUpdated', update);
  expect(store.getState().live.bySymbol.XAUUSD).toEqual(update);
});

test('subscribes again after a reconnect', async () => {
  const { store, hubs } = setUp();
  store.dispatch(signedIn('token-1'));
  await flush();
  hubs[0].reconnect();
  await flush();
  expect(hubs[0].hub.invoke).toHaveBeenCalledTimes(2);
  expect(store.getState().live.status).toBe('connected');
});

test('a second sign-in leaves exactly one open connection', async () => {
  const { store, hubs } = setUp();
  store.dispatch(signedIn('token-1'));
  await flush();
  store.dispatch(signedIn('token-2'));
  await flush();
  expect(hubs).toHaveLength(2);
  expect(hubs[0].hub.stop).toHaveBeenCalled();
  expect(hubs[1].hub.state).toBe(HubConnectionState.Connected);
});

test('stops the connection on sign-out', async () => {
  const { store, hubs } = setUp();
  store.dispatch(signedIn('token-1'));
  await flush();
  store.dispatch(signedOut());
  await flush();
  expect(hubs[0].hub.stop).toHaveBeenCalled();
  expect(store.getState().live.status).toBe('idle');
});

test('signs out when the connection closes and /users/me answers 401', async () => {
  const { store, hubs } = setUp();
  store.dispatch(signedIn('token-1'));
  await flush();
  usersMeAnswers(401);
  hubs[0].hub.start.mockRejectedValueOnce(new Error('Unauthorized'));
  hubs[0].close();
  await flush();
  await flush();
  expect(store.getState().auth.token).toBeNull();
  expect(hubs[0].hub.stop).toHaveBeenCalled();
});

test('stays signed in and connects again when /users/me answers 200', async () => {
  jest.useFakeTimers();
  const { store, hubs } = setUp();
  store.dispatch(signedIn('token-1'));
  await jest.advanceTimersByTimeAsync(0);
  usersMeAnswers(200);
  hubs[0].hub.start.mockRejectedValueOnce(new Error('Network down'));
  hubs[0].close();
  await jest.advanceTimersByTimeAsync(10_000);
  expect(store.getState().auth.token).toBe('token-1');
  expect(hubs[0].hub.start).toHaveBeenCalledTimes(3);
  expect(store.getState().live.status).toBe('connected');
});

test('ExplanationReady makes explanation queries load again', async () => {
  const explanationsApi = apiSlice.injectEndpoints({
    endpoints: (build) => ({
      listExplanations: build.query<unknown, void>({
        query: () => '/explanations',
        providesTags: ['Explanation'],
      }),
    }),
  });
  usersMeAnswers(200);
  const { store, hubs } = setUp();
  store.dispatch(signedIn('token-1'));
  store.dispatch(explanationsApi.endpoints.listExplanations.initiate());
  await flush();
  expect(globalThis.fetch).toHaveBeenCalledTimes(1);
  hubs[0].send('ExplanationReady', { symbol: 'XAUUSD', explanationId: 12, status: 'Published' });
  await flush();
  await flush();
  expect(globalThis.fetch).toHaveBeenCalledTimes(2);
});

test('PriceUpdated makes the moves list load again', async () => {
  usersMeAnswers(200);
  const { store, hubs } = setUp();
  store.dispatch(signedIn('token-1'));
  store.dispatch(pricesApi.endpoints.getEvents.initiate());
  await flush();
  expect(globalThis.fetch).toHaveBeenCalledTimes(1);
  hubs[0].send('PriceUpdated', update);
  await flush();
  await flush();
  expect(globalThis.fetch).toHaveBeenCalledTimes(2);
});
