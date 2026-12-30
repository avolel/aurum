/** @jest-environment node */
import { makeStore } from '../../store/aurumStore';
import { authApi } from './authApi';

test('a refused sign-in keeps its 401, so the screen can say the password is wrong', async () => {
  globalThis.fetch = jest.fn().mockResolvedValue(
    new Response(JSON.stringify({ success: false }), {
      status: 401,
      headers: { 'Content-Type': 'application/json' },
    }),
  );
  const store = makeStore(() => {
    throw new Error('no hub in this test');
  });

  const result = await store.dispatch(authApi.endpoints.signIn.initiate({ userName: 'bob', password: 'wrong' }));

  expect(result.error).toMatchObject({ status: 401 });
});
