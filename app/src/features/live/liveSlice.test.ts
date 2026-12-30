import { signedOut } from '../auth/authSlice';
import type { PriceUpdate } from '../../models/prices/PriceUpdate.model';
import reducer, { hubStatusChanged, priceReceived } from './liveSlice';

const noWindows: PriceUpdate['windows'] = {
  '1m': null,
  '5m': null,
  '15m': null,
  '1h': null,
  '4h': null,
  '1d': null,
};

const withPrice: PriceUpdate = {
  symbol: 'XAUUSD',
  quote: {
    mid: 2650.5,
    bid: 2650.1,
    ask: 2650.9,
    observedAt: '2026-12-29T14:00:00+00:00',
    sourceCode: 'goldapi',
    isFallback: false,
    age: '00:00:04.5000000',
    isStale: false,
  },
  windows: noWindows,
};

test('starts idle with no prices', () => {
  expect(reducer(undefined, { type: 'init' })).toEqual({ status: 'idle', bySymbol: {} });
});

test('stores an update under its symbol', () => {
  const state = reducer(undefined, priceReceived(withPrice));
  expect(state.bySymbol.XAUUSD).toEqual(withPrice);
});

test('a newer update replaces the older one, even with no price in it', () => {
  const noPrice: PriceUpdate = { symbol: 'XAUUSD', quote: null, windows: noWindows };
  const state = reducer(reducer(undefined, priceReceived(withPrice)), priceReceived(noPrice));
  expect(state.bySymbol.XAUUSD.quote).toBeNull();
});

test('tracks the connection status', () => {
  const state = reducer(undefined, hubStatusChanged('reconnecting'));
  expect(state.status).toBe('reconnecting');
});

test('clears on sign-out', () => {
  const connected = reducer(reducer(undefined, priceReceived(withPrice)), hubStatusChanged('connected'));
  expect(reducer(connected, signedOut())).toEqual({ status: 'idle', bySymbol: {} });
});
