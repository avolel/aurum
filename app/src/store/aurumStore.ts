import { combineReducers, configureStore, createListenerMiddleware } from '@reduxjs/toolkit';
import authReducer, { signedIn, signedOut } from '../features/auth/authSlice';
import { runLiveConnection } from '../features/live/liveConnection';
import liveReducer from '../features/live/liveSlice';
import { createPriceHub, type CreatePriceHub } from '../features/live/priceHub';
import { apiSlice } from '../services/api';

const TOKEN_KEY = 'aurum.token';

const rootReducer = combineReducers({
  auth: authReducer,
  live: liveReducer,
  [apiSlice.reducerPath]: apiSlice.reducer,
});

export function makeStore(createHub: CreatePriceHub) {
  const listenerMiddleware = createListenerMiddleware();
  const startAppListening = listenerMiddleware.startListening.withTypes<RootState, AppDispatch>();

  startAppListening({
    actionCreator: signedIn,
    effect: (action) => localStorage.setItem(TOKEN_KEY, action.payload),
  });

  startAppListening({
    actionCreator: signedOut,
    effect: (_action, listenerApi) => {
      localStorage.removeItem(TOKEN_KEY);
      listenerApi.dispatch(apiSlice.util.resetApiState());
    },
  });

  startAppListening({
    actionCreator: signedIn,
    effect: (_action, listenerApi) => runLiveConnection(createHub, listenerApi),
  });

  const store = configureStore({
    reducer: rootReducer,
    middleware: (getDefaultMiddleware) =>
      getDefaultMiddleware().prepend(listenerMiddleware.middleware).concat(apiSlice.middleware),
  });

  const savedToken = localStorage.getItem(TOKEN_KEY);
  if (savedToken) store.dispatch(signedIn(savedToken));

  return store;
}

export const store = makeStore(createPriceHub);

export type RootState = ReturnType<typeof rootReducer>;
export type AppDispatch = ReturnType<typeof makeStore>['dispatch'];
