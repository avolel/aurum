import { Slot } from 'expo-router';
import { StyleSheet, Text, View } from 'react-native';
import { Provider } from 'react-redux';
import { store } from '../src/store/aurumStore';

export default function RootLayout() {
  return (
    <Provider store={store}>
      <View style={styles.root}>
        <View style={styles.screen}>
          <Slot />
        </View>
        <Text style={styles.disclaimer}>
          Aurum is an information and analysis product. All AI explanations, price analysis, news
          summaries and explanations of causes are for education and information only, and are not
          financial advice.
        </Text>
      </View>
    </Provider>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1, backgroundColor: '#fff' },
  screen: { flex: 1 },
  disclaimer: { padding: 12, fontSize: 11, color: '#555', borderTopWidth: 1, borderTopColor: '#ddd' },
});
