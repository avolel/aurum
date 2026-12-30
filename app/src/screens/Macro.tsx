import { ScrollView, StyleSheet, Text, View } from 'react-native';
import { useGetMacroSnapshotQuery } from '../features/macro/macroApi';

export default function Macro() {
  const { data, isLoading, isError } = useGetMacroSnapshotQuery();
  const figures = data?.data ?? [];

  return (
    <ScrollView contentContainerStyle={styles.root}>
      <Text style={styles.title}>Economic figures</Text>

      {isLoading && <Text style={styles.muted}>Loading the figures…</Text>}
      {isError && <Text style={styles.failed}>Couldn't load the figures.</Text>}
      {!isLoading && !isError && figures.length === 0 && (
        <Text style={styles.muted}>No figures stored yet. The server fetches them every six hours.</Text>
      )}

      {figures.map((figure) => (
        <View key={figure.code} style={styles.row}>
          <View style={styles.rowTop}>
            <Text style={styles.name}>{figure.title}</Text>
            <Text style={styles.value}>
              {figure.value.toLocaleString()}
              {figure.units ? ` ${figure.units}` : ''}
            </Text>
          </View>
          <Text style={styles.muted}>
            For {figure.observedOn}
            {figure.releasedAt ? `, released ${new Date(figure.releasedAt).toLocaleDateString()}` : ''}
          </Text>
          <Text style={styles.muted}>
            {figure.ageDays === 0 ? 'Today' : `${figure.ageDays} ${figure.ageDays === 1 ? 'day' : 'days'} old`}
          </Text>
        </View>
      ))}
    </ScrollView>
  );
}

const styles = StyleSheet.create({
  root: { padding: 16, gap: 12, maxWidth: 720, width: '100%', alignSelf: 'center' },
  title: { fontSize: 20, fontWeight: '600' },
  row: { borderWidth: 1, borderColor: '#ddd', borderRadius: 4, padding: 12, gap: 4 },
  rowTop: { flexDirection: 'row', justifyContent: 'space-between', gap: 12 },
  name: { fontWeight: '600', flexShrink: 1 },
  value: { fontWeight: '600' },
  muted: { color: '#666' },
  failed: { color: '#b00020' },
});
