import { createSlice, type PayloadAction } from '@reduxjs/toolkit';
import { signedOut } from '../auth/authSlice';
import type { PriceUpdate } from '../../models/prices/PriceUpdate.model';

export type HubStatus = 'idle' | 'connecting' | 'connected' | 'reconnecting';

interface LiveState {
  status: HubStatus;
  bySymbol: Record<string, PriceUpdate>;
}

const initialState: LiveState = { status: 'idle', bySymbol: {} };

const liveSlice = createSlice({
  name: 'live',
  initialState,
  reducers: {
    priceReceived: (state, action: PayloadAction<PriceUpdate>) => {
      state.bySymbol[action.payload.symbol] = action.payload;
    },
    hubStatusChanged: (state, action: PayloadAction<HubStatus>) => {
      state.status = action.payload;
    },
  },
  extraReducers: (builder) => {
    builder.addCase(signedOut, () => initialState);
  },
});

export const { priceReceived, hubStatusChanged } = liveSlice.actions;
export default liveSlice.reducer;
