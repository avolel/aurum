/** @jest-environment node */
import { makeStore } from '../../store/aurumStore';
import { authApi } from '../auth/authApi';
import { usersApi } from './usersApi';

const answer = (data: unknown) =>
  new Response(JSON.stringify({ success: true, data, message: null, statusCode: 200, errors: null }), {
    status: 200,
    headers: { 'Content-Type': 'application/json' },
  });

const requestOf = (call: unknown[]) => call[0] as Request;

function setUp(...answers: unknown[]) {
  const fetchMock = jest.fn();
  for (const data of answers) fetchMock.mockResolvedValueOnce(answer(data));
  globalThis.fetch = fetchMock;
  const store = makeStore(() => {
    throw new Error('no hub in this test');
  });
  return { store, fetchMock };
}

test('changing a status loads the user list again', async () => {
  const { store, fetchMock } = setUp([], true, []);
  store.dispatch(usersApi.endpoints.getUsers.initiate());
  await new Promise((resolve) => setTimeout(resolve, 0));

  await store.dispatch(usersApi.endpoints.setUserStatus.initiate({ id: 3, status: 'Locked' }));
  await new Promise((resolve) => setTimeout(resolve, 0));

  const status = requestOf(fetchMock.mock.calls[1]);
  expect([status.method, new URL(status.url).pathname]).toEqual(['PUT', '/api/v1/users/3/status']);
  expect(await status.json()).toEqual({ status: 'Locked' });
  expect(fetchMock).toHaveBeenCalledTimes(3);
  expect(new URL(requestOf(fetchMock.mock.calls[2]).url).pathname).toBe('/api/v1/users');
});

test('a new password is sent to that user, and sign out everyone else deletes the sessions', async () => {
  const { store, fetchMock } = setUp(true, true);
  await store.dispatch(usersApi.endpoints.setUserPassword.initiate({ id: 3, newPassword: 'a long enough password' }));
  await store.dispatch(usersApi.endpoints.signOutEveryoneElse.initiate());

  const password = requestOf(fetchMock.mock.calls[0]);
  expect([password.method, new URL(password.url).pathname]).toEqual(['PUT', '/api/v1/users/3/password']);
  expect(await password.json()).toEqual({ newPassword: 'a long enough password' });
  const signOut = requestOf(fetchMock.mock.calls[1]);
  expect([signOut.method, new URL(signOut.url).pathname]).toEqual(['DELETE', '/api/v1/sessions']);
});

test('creating a user loads the user list again', async () => {
  const { store, fetchMock } = setUp([], { id: 4 }, []);
  store.dispatch(usersApi.endpoints.getUsers.initiate());
  await new Promise((resolve) => setTimeout(resolve, 0));

  await store.dispatch(
    usersApi.endpoints.createUser.initiate({ userName: 'bob', password: 'a long enough password', role: 'User' }),
  );
  await new Promise((resolve) => setTimeout(resolve, 0));

  const create = requestOf(fetchMock.mock.calls[1]);
  expect([create.method, new URL(create.url).pathname]).toEqual(['POST', '/api/v1/users']);
  expect(await create.json()).toEqual({ userName: 'bob', password: 'a long enough password', role: 'User' });
  expect(fetchMock).toHaveBeenCalledTimes(3);
});

test('your own password goes to /users/me/password with both passwords', async () => {
  const { store, fetchMock } = setUp(true);
  await store.dispatch(
    usersApi.endpoints.changeOwnPassword.initiate({ currentPassword: 'the old password', newPassword: 'a long enough password' }),
  );

  const change = requestOf(fetchMock.mock.calls[0]);
  expect([change.method, new URL(change.url).pathname]).toEqual(['PUT', '/api/v1/users/me/password']);
  expect(await change.json()).toEqual({ currentPassword: 'the old password', newPassword: 'a long enough password' });
});

test('finishing setup sends the password and profile, then loads the current user again', async () => {
  const { store, fetchMock } = setUp({ mustChangePassword: true }, true, { mustChangePassword: false });
  store.dispatch(authApi.endpoints.getCurrentUser.initiate());
  await new Promise((resolve) => setTimeout(resolve, 0));

  const body = {
    newPassword: 'a long enough password',
    profile: { firstName: 'Bob', lastName: 'Stone', displayName: '', email: '' },
  };
  await store.dispatch(usersApi.endpoints.completeSetup.initiate(body));
  await new Promise((resolve) => setTimeout(resolve, 0));

  const setup = requestOf(fetchMock.mock.calls[1]);
  expect([setup.method, new URL(setup.url).pathname]).toEqual(['PUT', '/api/v1/users/me/setup']);
  expect(await setup.json()).toEqual(body);
  expect(fetchMock).toHaveBeenCalledTimes(3);
  expect(new URL(requestOf(fetchMock.mock.calls[2]).url).pathname).toBe('/api/v1/users/me');
  expect(authApi.endpoints.getCurrentUser.select()(store.getState()).data?.data?.mustChangePassword).toBe(false);
});

test('saving your profile sends it to /users/me/profile, then loads the current user again', async () => {
  const profile = { firstName: 'Bob', lastName: 'Stone', displayName: 'Bobby', email: 'bob@example.com' };
  const { store, fetchMock } = setUp({ profile: null }, true, { profile });
  store.dispatch(authApi.endpoints.getCurrentUser.initiate());
  await new Promise((resolve) => setTimeout(resolve, 0));

  await store.dispatch(usersApi.endpoints.saveOwnProfile.initiate(profile));
  await new Promise((resolve) => setTimeout(resolve, 0));

  const save = requestOf(fetchMock.mock.calls[1]);
  expect([save.method, new URL(save.url).pathname]).toEqual(['PUT', '/api/v1/users/me/profile']);
  expect(await save.json()).toEqual(profile);
  expect(fetchMock).toHaveBeenCalledTimes(3);
  expect(authApi.endpoints.getCurrentUser.select()(store.getState()).data?.data?.profile).toEqual(profile);
});
