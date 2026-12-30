import { useEffect, useState } from 'react';
import { Link, router, useLocalSearchParams } from 'expo-router';
import { Pressable, ScrollView, StyleSheet, Text, View } from 'react-native';
import { useGetExplanationsInfiniteQuery } from '../features/explanations/explanationsApi';
import PriceChart from '../features/prices/PriceChart';
import { useGetEventsQuery, useGetHistoryInfiniteQuery } from '../features/prices/pricesApi';
import { useAppSelector } from '../hooks/useAppSelector';
import type { WindowCode } from '../models/prices/PriceUpdate.model';

const WINDOWS: WindowCode[] = ['1m', '5m', '15m', '1h', '4h', '1d'];
const STALE_AFTER_SECONDS = 30 * 60;
const RANGES = [
  { code: '1d', label: '1 day', hours: 24 },
  { code: '1w', label: '1 week', hours: 7 * 24 },
  { code: '4w', label: '4 weeks', hours: 28 * 24 },
];
const HOUR_MS = 60 * 60 * 1000;

export default function Dashboard() {
  const status = useAppSelector((state) => state.live.status);
  const update = useAppSelector((state) => state.live.bySymbol.XAUUSD);
  const { data, isLoading, isError } = useGetEventsQuery();
  const explanations = useGetExplanationsInfiniteQuery({ status: null, limit: 5 }, { skip: !update });
  const latestExplanations = explanations.data?.pages[0]?.data?.items ?? [];
  const [now, setNow] = useState(Date.now());
  const { range } = useLocalSearchParams<{ range?: string }>();
  const selected = RANGES.find((r) => r.code === range) ?? RANGES[0];
  const from = new Date(Math.floor((now - selected.hours * HOUR_MS) / HOUR_MS) * HOUR_MS).toISOString();
  const history = useGetHistoryInfiniteQuery({ from });
  const { hasNextPage, isFetching, isError: historyFailed, fetchNextPage, currentData } = history;
  const [loadedPages, setLoadedPages] = useState(currentData?.pages);

  useEffect(() => {
    if (hasNextPage && !isFetching && !historyFailed) fetchNextPage();
  }, [hasNextPage, isFetching, historyFailed, fetchNextPage]);

  useEffect(() => {
    if (currentData && !hasNextPage && !isFetching) setLoadedPages(currentData.pages);
  }, [currentData, hasNextPage, isFetching]);

  useEffect(() => {
    const timer = setInterval(() => setNow(Date.now()), 1000);
    return () => clearInterval(timer);
  }, []);

  const quote = update?.quote ?? null;
  const ageSeconds = quote ? Math.max(0, Math.floor((now - Date.parse(quote.observedAt)) / 1000)) : 0;
  const isStale = quote !== null && (quote.isStale || ageSeconds > STALE_AFTER_SECONDS);
  const age =
    ageSeconds < 60
      ? `${ageSeconds} s`
      : ageSeconds < 3600
        ? `${Math.floor(ageSeconds / 60)} min`
        : `${Math.floor(ageSeconds / 3600)} h ${Math.floor((ageSeconds % 3600) / 60)} min`;
  const events = data?.data?.items ?? [];

  return (
    <ScrollView contentContainerStyle={styles.root}>
      {status === 'connecting' && <Text style={styles.muted}>Connecting to the server…</Text>}
      {status === 'reconnecting' && (
        <Text style={styles.warning}>Connection lost, reconnecting. The price below may be out of date.</Text>
      )}

      <View style={styles.card}>
        <Text style={styles.heading}>Gold (XAU/USD)</Text>
        {!update && <Text style={styles.muted}>Waiting for the first price…</Text>}
        {update && !quote && <Text style={styles.muted}>The server has no price yet.</Text>}
        {quote && (
          <>
            {isStale && (
              <Text style={styles.stale}>Stale: this price is too old to trust. The sources may be down.</Text>
            )}
            <Text style={[styles.mid, isStale && styles.midStale]}>{quote.mid.toFixed(2)}</Text>
            <Text>
              Buy {quote.ask === null ? '—' : quote.ask.toFixed(2)} · Sell {quote.bid === null ? '—' : quote.bid.toFixed(2)}
            </Text>
            <Text style={styles.muted}>
              From {quote.sourceCode} · {age} old
            </Text>
            {quote.isFallback && (
              <Text style={styles.warning}>From a backup source: the main source isn't answering.</Text>
            )}
          </>
        )}
      </View>

      <View style={styles.card}>
        <View style={styles.ranges}>
          {RANGES.map((r) => (
            <Pressable
              key={r.code}
              onPress={() => router.setParams({ range: r.code })}
              style={[styles.range, r.code === selected.code && styles.rangeSelected]}
            >
              <Text style={r.code === selected.code ? styles.rangeSelectedText : undefined}>{r.label}</Text>
            </Pressable>
          ))}
        </View>
        {history.isLoading && <Text style={styles.muted}>Loading the chart…</Text>}
        {history.isError && <Text style={styles.warning}>Couldn't load the price history.</Text>}
        <PriceChart pages={loadedPages ?? currentData?.pages} live={quote} />
        <Text style={styles.muted}>Breaks in the line are times with no prices, such as weekends.</Text>
      </View>

      <View style={styles.windows}>
        {WINDOWS.map((code) => {
          const window = update?.windows[code] ?? null;
          return (
            <View key={code} style={styles.window}>
              <Text style={styles.muted}>{code}</Text>
              <Text
                style={
                  window === null ? styles.muted : window.deltaPercent >= 0 ? styles.up : styles.down
                }
              >
                {window === null
                  ? '—'
                  : `${window.deltaPercent > 0 ? '+' : ''}${window.deltaPercent.toFixed(2)}%`}
              </Text>
            </View>
          );
        })}
      </View>

      <View style={styles.card}>
        <Text style={styles.heading}>Latest explanations</Text>
        {!update && <Text style={styles.muted}>These load once the price is in.</Text>}
        {explanations.isLoading && <Text style={styles.muted}>Loading explanations…</Text>}
        {explanations.isError && <Text style={styles.warning}>Couldn't load the explanations.</Text>}
        {update && !explanations.isLoading && !explanations.isError && latestExplanations.length === 0 && (
          <Text style={styles.muted}>No explanations yet.</Text>
        )}
        {latestExplanations.map((item) => (
          <Link key={item.id} href={`/explanations/${item.id}`} style={styles.event}>
            <Text style={item.direction === 'Up' ? styles.up : styles.down}>{item.direction === 'Up' ? 'Rise' : 'Fall'}</Text>
            <Text style={styles.muted}>{new Date(item.moveStartedAt).toLocaleString()}</Text>
            {item.status === 'AwaitingConfirmation' && <Text style={styles.awaiting}>Needs confirmation</Text>}
            {item.status === 'Waiting' && <Text style={styles.muted}>Being written…</Text>}
            {item.status === 'Failed' && <Text style={styles.down}>Failed</Text>}
            {item.mainCause && (
              <Text>{item.mainCause.replace(/([a-z])([A-Z])/g, (_, a, b) => `${a} ${b.toLowerCase()}`)}</Text>
            )}
          </Link>
        ))}
        <Link href="/explanations" style={styles.link}>
          All explanations →
        </Link>
      </View>

      <View style={styles.card}>
        <Text style={styles.heading}>Recent moves</Text>
        {isLoading && <Text style={styles.muted}>Loading moves…</Text>}
        {isError && <Text style={styles.warning}>Couldn't load the moves. They'll load again with the next price.</Text>}
        {!isLoading && !isError && events.length === 0 && <Text style={styles.muted}>No big moves saved yet.</Text>}
        {events.map((event) => (
          <View key={`${event.detectedAt}-${event.windowCode}`} style={styles.event}>
            <Text style={styles.muted}>{new Date(event.detectedAt).toLocaleString()}</Text>
            <Text>{event.windowCode}</Text>
            <Text style={event.direction === 'Up' ? styles.up : styles.down}>
              {`${event.deltaPercent > 0 ? '+' : ''}${event.deltaPercent.toFixed(2)}%`}
            </Text>
            <Text style={styles.muted}>
              {event.startMid.toFixed(2)} → {event.endMid.toFixed(2)}
            </Text>
          </View>
        ))}
      </View>
    </ScrollView>
  );
}

const styles = StyleSheet.create({
  root: { padding: 16, gap: 16, maxWidth: 720, width: '100%', alignSelf: 'center' },
  card: { borderWidth: 1, borderColor: '#ddd', borderRadius: 4, padding: 16, gap: 6 },
  heading: { fontSize: 16, fontWeight: '600' },
  mid: { fontSize: 36, fontWeight: '700' },
  midStale: { color: '#888' },
  muted: { color: '#666' },
  warning: { color: '#8a5a00', backgroundColor: '#fff4d6', padding: 8, borderRadius: 4 },
  stale: { color: '#fff', backgroundColor: '#b00020', padding: 8, borderRadius: 4, fontWeight: '600' },
  ranges: { flexDirection: 'row', gap: 8 },
  range: { borderWidth: 1, borderColor: '#ccc', borderRadius: 4, paddingVertical: 4, paddingHorizontal: 10 },
  rangeSelected: { backgroundColor: '#111', borderColor: '#111' },
  rangeSelectedText: { color: '#fff' },
  windows: { flexDirection: 'row', flexWrap: 'wrap', gap: 8 },
  window: { flexGrow: 1, minWidth: 90, borderWidth: 1, borderColor: '#ddd', borderRadius: 4, padding: 10, alignItems: 'center' },
  up: { color: '#0a7d32', fontWeight: '600' },
  awaiting: { color: '#8a5a00', backgroundColor: '#fff4d6', paddingHorizontal: 6, borderRadius: 4, fontWeight: '600' },
  link: { color: '#0a58ca' },
  down: { color: '#b00020', fontWeight: '600' },
  event: { flexDirection: 'row', flexWrap: 'wrap', gap: 12, paddingVertical: 4, borderTopWidth: 1, borderTopColor: '#eee' },
});
