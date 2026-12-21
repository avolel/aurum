import { createSlice } from '@reduxjs/toolkit';

interface AuthState {
  token: string | null;
}

const initialState: AuthState = { token: null };

const authSlice = createSlice({
  name: 'auth',
  initialState,
  reducers: {
    signedOut: (state) => {
      state.token = null;
    },
  },
});

export const { signedOut } = authSlice.actions;
export default authSlice.reducer;
