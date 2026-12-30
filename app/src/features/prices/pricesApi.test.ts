/** @jest-environment node */
import { makeStore } from '../../store/aurumStore';
import { pricesApi } from './pricesApi';

const page = (items: { observedAt: string; mid: number }[], nextCursor: string | null) =>
  new Response(
    JSON.stringify({
      success: true,
      data: { items: items.map((t) => ({ ...t, receivedAt: t.observedAt, bid: null, ask: null, sourceCode: 'goldapi' })), nextCursor },
      message: null,
      statusCode: 200,
      errors: null,
    }),
    { status: 200, headers: { 'Content-Type': 'application/json' } },
  );

test('the history loads page by page, sending each page its cursor', async () => {
  const fetchMock = jest
    .fn()
    .mockResolvedValueOnce(page([{ observedAt: '2026-12-21T10:00:00Z', mid: 2660 }], 'cursor-1'))
    .mockResolvedValueOnce(page([{ observedAt: '2026-12-21T10:15:00Z', mid: 2661 }], null));
  globalThis.fetch = fetchMock;
  const store = makeStore(() => {
    throw new Error('no hub in this test');
  });
  const from = '2026-12-20T10:00:00.000Z';

  await store.dispatch(pricesApi.endpoints.getHistory.initiate({ from }));
  const first = await store.dispatch(pricesApi.endpoints.getHistory.initiate({ from }, { direction: 'forward' }));

  const urls = fetchMock.mock.calls.map(([request]: [Request]) => new URL(request.url));
  expect(urls[0].searchParams.get('from')).toBe(from);
  expect(urls[0].searchParams.has('cursor')).toBe(false);
  expect(urls[1].searchParams.get('cursor')).toBe('cursor-1');
  expect(first.data?.pages.flatMap((p) => p.data?.items.map((t) => t.mid) ?? [])).toEqual([2660, 2661]);
  expect(first.hasNextPage).toBe(false);
});
