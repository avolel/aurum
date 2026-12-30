/** @jest-environment node */
import { apiSlice } from '../../services/api';
import { makeStore } from '../../store/aurumStore';
import { explanationsApi } from './explanationsApi';

const answer = (data: unknown) =>
  new Response(JSON.stringify({ success: true, data, message: null, statusCode: 200, errors: null }), {
    status: 200,
    headers: { 'Content-Type': 'application/json' },
  });

const urlOf = (call: unknown[]) => new URL((call[0] as Request).url);

function setUp(...answers: unknown[]) {
  const fetchMock = jest.fn();
  for (const data of answers) fetchMock.mockResolvedValueOnce(answer(data));
  globalThis.fetch = fetchMock;
  const store = makeStore(() => {
    throw new Error('no hub in this test');
  });
  return { store, fetchMock };
}

test('the status filter is sent, and "all" sends none', async () => {
  const { store, fetchMock } = setUp({ items: [], nextCursor: null }, { items: [], nextCursor: null });
  await store.dispatch(explanationsApi.endpoints.getExplanations.initiate({ status: 'AwaitingConfirmation', limit: 20 }));
  await store.dispatch(explanationsApi.endpoints.getExplanations.initiate({ status: null, limit: 20 }));
  expect(urlOf(fetchMock.mock.calls[0]).searchParams.get('status')).toBe('AwaitingConfirmation');
  expect(urlOf(fetchMock.mock.calls[1]).searchParams.has('status')).toBe(false);
});

test('the next page is asked for with the first page\'s cursor', async () => {
  const { store, fetchMock } = setUp({ items: [], nextCursor: 'cursor-1' }, { items: [], nextCursor: null });
  const arg = { status: null, limit: 20 };
  await store.dispatch(explanationsApi.endpoints.getExplanations.initiate(arg));
  const result = await store.dispatch(explanationsApi.endpoints.getExplanations.initiate(arg, { direction: 'forward' }));
  expect(urlOf(fetchMock.mock.calls[1]).searchParams.get('cursor')).toBe('cursor-1');
  expect(result.hasNextPage).toBe(false);
});

test('marking the Explanation tag out of date loads the list and the detail again', async () => {
  const page = { items: [], nextCursor: null };
  const detail = { id: 12 };
  const { store, fetchMock } = setUp(page, detail, page, detail);
  store.dispatch(explanationsApi.endpoints.getExplanations.initiate({ status: null, limit: 20 }));
  store.dispatch(explanationsApi.endpoints.getExplanation.initiate(12));
  await new Promise((resolve) => setTimeout(resolve, 0));
  expect(fetchMock).toHaveBeenCalledTimes(2);

  store.dispatch(apiSlice.util.invalidateTags(['Explanation']));
  await new Promise((resolve) => setTimeout(resolve, 0));
  await new Promise((resolve) => setTimeout(resolve, 0));

  const paths = fetchMock.mock.calls.map((call) => urlOf(call).pathname);
  expect(paths.slice(2).sort()).toEqual(['/api/v1/explanations', '/api/v1/explanations/12']);
});

test('a new explanation reloads only the first page of the list', async () => {
  const { store, fetchMock } = setUp(
    { items: [], nextCursor: 'cursor-1' },
    { items: [], nextCursor: null },
    { items: [], nextCursor: 'cursor-1' },
  );
  const arg = { status: null, limit: 20 };
  store.dispatch(explanationsApi.endpoints.getExplanations.initiate(arg));
  await new Promise((resolve) => setTimeout(resolve, 0));
  await store.dispatch(explanationsApi.endpoints.getExplanations.initiate(arg, { direction: 'forward' }));
  expect(fetchMock).toHaveBeenCalledTimes(2);

  store.dispatch(apiSlice.util.invalidateTags(['Explanation']));
  await new Promise((resolve) => setTimeout(resolve, 0));
  await new Promise((resolve) => setTimeout(resolve, 0));

  expect(fetchMock).toHaveBeenCalledTimes(3);
  expect(urlOf(fetchMock.mock.calls[2]).searchParams.has('cursor')).toBe(false);
  expect(explanationsApi.endpoints.getExplanations.select(arg)(store.getState()).data?.pages).toHaveLength(1);
});
