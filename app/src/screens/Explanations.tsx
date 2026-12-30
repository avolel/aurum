import { Link, router, useLocalSearchParams } from 'expo-router';
import { Pressable, ScrollView, StyleSheet, Text, View } from 'react-native';
import { useGetExplanationsInfiniteQuery } from '../features/explanations/explanationsApi';
import type { ExplanationStatus } from '../models/explanations/ExplanationListItemDto.model';

const FILTERS: { code: ExplanationStatus | 'all'; label: string }[] = [
  { code: 'all', label: 'All' },
  { code: 'Published', label: 'Published' },
  { code: 'AwaitingConfirmation', label: 'Needs confirmation' },
  { code: 'Waiting', label: 'Being written' },
  { code: 'Failed', label: 'Failed' },
];

export default function Explanations() {
  const { status } = useLocalSearchParams<{ status?: string }>();
  const selected = FILTERS.find((f) => f.code === status) ?? FILTERS[0];
  const { data, isLoading, isError, hasNextPage, isFetchingNextPage, fetchNextPage } =
    useGetExplanationsInfiniteQuery({
      status: selected.code === 'all' ? null : selected.code,
      limit: 20,
    });
  const items = (data?.pages ?? []).flatMap((page) => page.data?.items ?? []);

  return (
    <ScrollView contentContainerStyle={styles.root}>
      <Text style={styles.title}>Explanations</Text>

      <View style={styles.filters}>
        {FILTERS.map((f) => (
          <Pressable
            key={f.code}
            onPress={() => router.setParams({ status: f.code === 'all' ? undefined : f.code })}
            style={[styles.filter, f.code === selected.code && styles.filterSelected]}
          >
            <Text style={f.code === selected.code ? styles.filterSelectedText : undefined}>{f.label}</Text>
          </Pressable>
        ))}
      </View>

      {isLoading && <Text style={styles.muted}>Loading explanations…</Text>}
      {isError && <Text style={styles.failed}>Couldn't load the explanations.</Text>}
      {!isLoading && !isError && items.length === 0 && <Text style={styles.muted}>No explanations here yet.</Text>}

      {items.map((item) => (
        <Link key={item.id} href={`/explanations/${item.id}`} asChild>
          <Pressable style={[styles.row, item.status === 'AwaitingConfirmation' && styles.rowAwaiting]}>
            <View style={styles.rowTop}>
              <Text style={item.direction === 'Up' ? styles.up : styles.down}>
                {item.direction === 'Up' ? 'Rise' : 'Fall'}
                {item.largestDeltaPercent === null
                  ? ''
                  : ` ${item.largestDeltaPercent > 0 ? '+' : ''}${item.largestDeltaPercent.toFixed(2)}%`}
              </Text>
              <Text style={styles.muted}>{new Date(item.moveStartedAt).toLocaleString()}</Text>
            </View>

            {item.status === 'Waiting' && <Text style={styles.muted}>Being written by the AI model…</Text>}
            {item.status === 'Failed' && (
              <Text style={styles.failed}>Failed: {item.reason ?? 'no reason given'}</Text>
            )}
            {item.status === 'AwaitingConfirmation' && (
              <Text style={styles.awaiting}>
                Needs confirmation: {item.reason ?? 'the check did not pass'}
              </Text>
            )}
            {item.mainCause && (
              <Text style={styles.cause}>
                {item.mainCause.replace(/([a-z])([A-Z])/g, (_, a, b) => `${a} ${b.toLowerCase()}`)}
                {item.confidence === null ? '' : ` · ${item.confidence}% confident`}
              </Text>
            )}
            {item.summary && <Text numberOfLines={2}>{item.summary}</Text>}
          </Pressable>
        </Link>
      ))}

      {hasNextPage && (
        <Pressable style={styles.more} onPress={() => fetchNextPage()} disabled={isFetchingNextPage}>
          <Text>{isFetchingNextPage ? 'Loading…' : 'Load more'}</Text>
        </Pressable>
      )}
    </ScrollView>
  );
}

const styles = StyleSheet.create({
  root: { padding: 16, gap: 12, maxWidth: 720, width: '100%', alignSelf: 'center' },
  title: { fontSize: 20, fontWeight: '600' },
  filters: { flexDirection: 'row', flexWrap: 'wrap', gap: 8 },
  filter: { borderWidth: 1, borderColor: '#ccc', borderRadius: 4, paddingVertical: 4, paddingHorizontal: 10 },
  filterSelected: { backgroundColor: '#111', borderColor: '#111' },
  filterSelectedText: { color: '#fff' },
  row: { borderWidth: 1, borderColor: '#ddd', borderRadius: 4, padding: 12, gap: 4 },
  rowAwaiting: { borderColor: '#d4a017', borderLeftWidth: 4 },
  rowTop: { flexDirection: 'row', justifyContent: 'space-between' },
  cause: { fontWeight: '600' },
  muted: { color: '#666' },
  awaiting: { color: '#8a5a00', backgroundColor: '#fff4d6', padding: 6, borderRadius: 4 },
  failed: { color: '#b00020' },
  up: { color: '#0a7d32', fontWeight: '600' },
  down: { color: '#b00020', fontWeight: '600' },
  more: { borderWidth: 1, borderColor: '#ccc', borderRadius: 4, padding: 10, alignItems: 'center' },
});
