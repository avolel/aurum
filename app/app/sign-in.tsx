import { useState } from 'react';
import { Redirect } from 'expo-router';
import { Pressable, StyleSheet, Text, TextInput, View } from 'react-native';
import { useSignInMutation } from '../src/features/auth/authApi';
import { signedIn } from '../src/features/auth/authSlice';
import { useAppDispatch } from '../src/hooks/useAppDispatch';
import { useAppSelector } from '../src/hooks/useAppSelector';

export default function SignIn() {
  const dispatch = useAppDispatch();
  const token = useAppSelector((state) => state.auth.token);
  const [signIn, { isLoading }] = useSignInMutation();
  const [userName, setUserName] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | null>(null);

  if (token) return <Redirect href="/" />;

  const submit = async () => {
    setError(null);
    const result = await signIn({ userName, password });
    if (result.data?.data) {
      dispatch(signedIn(result.data.data.token));
      return;
    }
    const status = result.error && 'status' in result.error ? result.error.status : null;
    if (status === 401) setError('Wrong user name or password, or the account is locked.');
    else if (status === 400) setError('Enter a user name and a password.');
    else setError("Couldn't sign in. Check the server is running, then try again.");
  };

  return (
    <View style={styles.root}>
      <Text style={styles.title}>Sign in to Aurum</Text>
      <TextInput
        style={styles.input}
        placeholder="User name"
        value={userName}
        onChangeText={setUserName}
        autoCapitalize="none"
        autoComplete="username"
      />
      <TextInput
        style={styles.input}
        placeholder="Password"
        value={password}
        onChangeText={setPassword}
        secureTextEntry
        autoComplete="current-password"
        onSubmitEditing={submit}
      />
      {error && <Text style={styles.error}>{error}</Text>}
      <Pressable style={styles.button} onPress={submit} disabled={isLoading}>
        <Text style={styles.buttonText}>{isLoading ? 'Signing in…' : 'Sign in'}</Text>
      </Pressable>
    </View>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1, justifyContent: 'center', alignSelf: 'center', width: '100%', maxWidth: 320, gap: 12, padding: 24 },
  title: { fontSize: 20, fontWeight: '600' },
  input: { borderWidth: 1, borderColor: '#ccc', borderRadius: 4, padding: 10 },
  error: { color: '#b00020' },
  button: { backgroundColor: '#111', borderRadius: 4, padding: 12, alignItems: 'center' },
  buttonText: { color: '#fff', fontWeight: '600' },
});
