import { configureStore, createListenerMiddleware } from '@reduxjs/toolkit';
import authReducer, { signedIn, signedOut } from '../features/auth/authSlice';
import { apiSlice } from '../services/api';

const TOKEN_KEY = 'aurum.token';

const listenerMiddleware = createListenerMiddleware();

listenerMiddleware.startListening({
  actionCreator: signedIn,
  effect: (action) => localStorage.setItem(TOKEN_KEY, action.payload),
});

listenerMiddleware.startListening({
  actionCreator: signedOut,
  effect: (_action, listenerApi) => {
    localStorage.removeItem(TOKEN_KEY);
    listenerApi.dispatch(apiSlice.util.resetApiState());
  },
});

export const store = configureStore({
  reducer: {
    auth: authReducer,
    [apiSlice.reducerPath]: apiSlice.reducer,
  },
  preloadedState: { auth: { token: localStorage.getItem(TOKEN_KEY) } },
  middleware: (getDefaultMiddleware) =>
    getDefaultMiddleware().prepend(listenerMiddleware.middleware).concat(apiSlice.middleware),
});

export type RootState = ReturnType<typeof store.getState>;
export type AppDispatch = typeof store.dispatch;
