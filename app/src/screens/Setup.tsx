import { useState } from 'react';
import { Pressable, ScrollView, StyleSheet, Text, TextInput } from 'react-native';
import { useCompleteSetupMutation } from '../features/users/usersApi';
import type { ApiResponse } from '../models/common/ApiResponse.model';
import type { UserProfileDto } from '../models/users/UserProfileDto.model';

export default function Setup({ profile }: { profile: UserProfileDto | null }) {
  const [completeSetup, { isLoading }] = useCompleteSetupMutation();
  const [newPassword, setNewPassword] = useState('');
  const [repeated, setRepeated] = useState('');
  const [firstName, setFirstName] = useState(profile?.firstName ?? '');
  const [lastName, setLastName] = useState(profile?.lastName ?? '');
  const [displayName, setDisplayName] = useState(profile?.displayName ?? '');
  const [email, setEmail] = useState(profile?.email ?? '');
  const [error, setError] = useState<string | null>(null);

  const submit = async () => {
    setError(null);
    if (newPassword !== repeated) {
      setError('The two new passwords are different.');
      return;
    }
    const result = await completeSetup({ newPassword, profile: { firstName, lastName, displayName, email } });
    if (!result.error) return;
    const body = (result.error as { data?: ApiResponse<unknown> }).data;
    const fieldError = body?.errors ? Object.values(body.errors)[0]?.[0] : undefined;
    setError(fieldError ?? body?.message ?? 'That didn’t work. Try again.');
  };

  return (
    <ScrollView contentContainerStyle={styles.root}>
      <Text style={styles.title}>Set up your account</Text>
      <Text style={styles.muted}>Replace your temporary password and say who you are. Then Aurum opens.</Text>

      <Text>New password, at least 12 characters</Text>
      <TextInput
        style={styles.input}
        aria-label="New password"
        value={newPassword}
        onChangeText={setNewPassword}
        secureTextEntry
        autoComplete="new-password"
      />
      <Text>New password again</Text>
      <TextInput
        style={styles.input}
        aria-label="New password again"
        value={repeated}
        onChangeText={setRepeated}
        secureTextEntry
        autoComplete="new-password"
      />
      <Text>First name</Text>
      <TextInput style={styles.input} aria-label="First name" value={firstName} onChangeText={setFirstName} />
      <Text>Last name</Text>
      <TextInput style={styles.input} aria-label="Last name" value={lastName} onChangeText={setLastName} />
      <Text>Display name (optional)</Text>
      <TextInput style={styles.input} aria-label="Display name" value={displayName} onChangeText={setDisplayName} />
      <Text>Email (optional)</Text>
      <TextInput
        style={styles.input}
        aria-label="Email"
        value={email}
        onChangeText={setEmail}
        autoCapitalize="none"
        inputMode="email"
      />

      {error && <Text style={styles.failed}>{error}</Text>}
      <Pressable style={styles.button} onPress={submit} disabled={isLoading}>
        <Text>{isLoading ? 'Saving…' : 'Save and continue'}</Text>
      </Pressable>
    </ScrollView>
  );
}

const styles = StyleSheet.create({
  root: { padding: 16, gap: 8, maxWidth: 420, width: '100%', alignSelf: 'center' },
  title: { fontSize: 20, fontWeight: '600' },
  input: { borderWidth: 1, borderColor: '#ccc', borderRadius: 4, padding: 8 },
  button: { borderWidth: 1, borderColor: '#ccc', borderRadius: 4, padding: 10, alignItems: 'center' },
  muted: { color: '#666' },
  failed: { color: '#b00020' },
});
