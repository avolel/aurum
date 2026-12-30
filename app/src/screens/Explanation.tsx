import { Link, useLocalSearchParams } from 'expo-router';
import { ScrollView, StyleSheet, Text, View } from 'react-native';
import { useGetExplanationQuery } from '../features/explanations/explanationsApi';

export default function Explanation() {
  const { id } = useLocalSearchParams<{ id: string }>();
  const explanationId = Number(id);
  const validId = Number.isInteger(explanationId) && explanationId > 0;
  const { data, isLoading, error } = useGetExplanationQuery(explanationId, { skip: !validId });
  const explanation = data?.data;
  const notFound = !validId || (error && 'status' in error && error.status === 404);

  return (
    <ScrollView contentContainerStyle={styles.root}>
      <Link href="/explanations" style={styles.back}>
        ← All explanations
      </Link>

      {isLoading && <Text style={styles.muted}>Loading the explanation…</Text>}
      {notFound && <Text style={styles.failed}>There's no explanation with this number.</Text>}
      {error && !notFound && <Text style={styles.failed}>Couldn't load the explanation.</Text>}

      {explanation && (
        <>
          <Text style={styles.title}>
            {explanation.direction === 'Up' ? 'Rise' : 'Fall'}
            {explanation.largestDeltaPercent === null
              ? ''
              : ` of ${explanation.largestDeltaPercent > 0 ? '+' : ''}${explanation.largestDeltaPercent.toFixed(2)}%`}
          </Text>
          <Text style={styles.muted}>
            {new Date(explanation.moveStartedAt).toLocaleString()} to{' '}
            {new Date(explanation.moveLastEventAt).toLocaleString()}
          </Text>

          {explanation.status === 'Waiting' && (
            <Text style={styles.muted}>The AI model is still writing this explanation.</Text>
          )}
          {explanation.status === 'Failed' && (
            <Text style={styles.failedBox}>Failed: {explanation.reason ?? 'no reason given'}</Text>
          )}
          {explanation.status === 'AwaitingConfirmation' && (
            <Text style={styles.awaiting}>
              Needs confirmation. The check of this explanation didn't pass, so treat it with care:{' '}
              {explanation.reason ?? 'no reason given'}
            </Text>
          )}

          {explanation.factors.length > 0 && (
            <View style={styles.card}>
              <Text style={styles.heading}>Causes</Text>
              {explanation.factors.map((factor) => (
                <View key={factor.cause} style={styles.factor}>
                  <Text style={factor.isMain ? styles.mainCause : undefined}>
                    {factor.cause.replace(/([a-z])([A-Z])/g, (_, a, b) => `${a} ${b.toLowerCase()}`)}
                    {factor.isMain ? ' (main cause)' : ''}
                  </Text>
                  <Text style={styles.muted}>{factor.confidence}% confident</Text>
                </View>
              ))}
            </View>
          )}

          {explanation.summary && (
            <View style={styles.card}>
              <Text style={styles.heading}>Explanation</Text>
              <Text>{explanation.summary}</Text>
            </View>
          )}

          {explanation.sourceCount > 0 && (
            <View style={styles.card}>
              <Text style={styles.heading}>Sources ({explanation.sourceCount})</Text>
              {explanation.sources.length === 0 && (
                <Text style={styles.muted}>The news feeds' terms allow only Admins to see the sources.</Text>
              )}
              {explanation.sources.map((source) => (
                <View key={source.position}>
                  {/^https?:\/\//.test(source.url) ? (
                    <Link href={source.url} target="_blank" style={styles.link}>
                      {source.position}. {source.title}
                    </Link>
                  ) : (
                    <Text>
                      {source.position}. {source.title}
                    </Text>
                  )}
                  <Text style={styles.muted}>
                    {source.source} · {new Date(source.publishedAt).toLocaleString()}
                  </Text>
                </View>
              ))}
            </View>
          )}

          {explanation.model && (
            <Text style={styles.muted}>
              Written by {explanation.model} · prompt {explanation.explainPromptVersion ?? '—'} · checked with
              prompt {explanation.checkPromptVersion ?? '—'}
              {explanation.checkScore === null ? '' : ` · check score ${explanation.checkScore}`}
            </Text>
          )}
        </>
      )}
    </ScrollView>
  );
}

const styles = StyleSheet.create({
  root: { padding: 16, gap: 12, maxWidth: 720, width: '100%', alignSelf: 'center' },
  back: { color: '#0a58ca' },
  title: { fontSize: 22, fontWeight: '700' },
  heading: { fontSize: 16, fontWeight: '600' },
  card: { borderWidth: 1, borderColor: '#ddd', borderRadius: 4, padding: 16, gap: 8 },
  factor: { flexDirection: 'row', justifyContent: 'space-between' },
  mainCause: { fontWeight: '700' },
  link: { color: '#0a58ca' },
  muted: { color: '#666' },
  failed: { color: '#b00020' },
  failedBox: { color: '#fff', backgroundColor: '#b00020', padding: 8, borderRadius: 4 },
  awaiting: { color: '#8a5a00', backgroundColor: '#fff4d6', padding: 8, borderRadius: 4, fontWeight: '600' },
});
