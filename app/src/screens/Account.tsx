import { useState } from 'react';
import { Pressable, ScrollView, StyleSheet, Text, TextInput } from 'react-native';
import { useGetCurrentUserQuery } from '../features/auth/authApi';
import { useChangeOwnPasswordMutation, useSaveOwnProfileMutation } from '../features/users/usersApi';
import type { ApiResponse } from '../models/common/ApiResponse.model';

export default function Account() {
  const { data: me } = useGetCurrentUserQuery();
  const profile = me?.data?.profile;
  const [saveOwnProfile, { isLoading: isSavingProfile }] = useSaveOwnProfileMutation();
  const [firstName, setFirstName] = useState(profile?.firstName ?? '');
  const [lastName, setLastName] = useState(profile?.lastName ?? '');
  const [displayName, setDisplayName] = useState(profile?.displayName ?? '');
  const [email, setEmail] = useState(profile?.email ?? '');
  const [profileNotice, setProfileNotice] = useState<{ text: string; failed: boolean } | null>(null);
  const [changeOwnPassword, { isLoading }] = useChangeOwnPasswordMutation();
  const [currentPassword, setCurrentPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [repeated, setRepeated] = useState('');
  const [notice, setNotice] = useState<{ text: string; failed: boolean } | null>(null);

  const submitProfile = async () => {
    const result = await saveOwnProfile({ firstName, lastName, displayName, email });
    if (!result.error) {
      setProfileNotice({ text: 'Your profile is saved.', failed: false });
      return;
    }
    const body = (result.error as { data?: ApiResponse<unknown> }).data;
    const fieldError = body?.errors ? Object.values(body.errors)[0]?.[0] : undefined;
    setProfileNotice({ text: fieldError ?? body?.message ?? 'That didn’t work. Try again.', failed: true });
  };

  const submit = async () => {
    if (newPassword !== repeated) {
      setNotice({ text: 'The two new passwords are different.', failed: true });
      return;
    }
    const result = await changeOwnPassword({ currentPassword, newPassword });
    if (!result.error) {
      setCurrentPassword('');
      setNewPassword('');
      setRepeated('');
      setNotice({ text: 'Your password is changed. You stay signed in here; your other sessions are ended.', failed: false });
      return;
    }
    const body = (result.error as { data?: ApiResponse<unknown> }).data;
    const fieldError = body?.errors ? Object.values(body.errors)[0]?.[0] : undefined;
    setNotice({ text: fieldError ?? body?.message ?? 'That didn’t work. Try again.', failed: true });
  };

  return (
    <ScrollView contentContainerStyle={styles.root}>
      <Text style={styles.title}>Your profile</Text>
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
      <Pressable style={styles.button} onPress={submitProfile} disabled={isSavingProfile}>
        <Text>Save profile</Text>
      </Pressable>
      {profileNotice && <Text style={profileNotice.failed ? styles.failed : styles.done}>{profileNotice.text}</Text>}

      <Text style={styles.title}>Change your password</Text>
      <TextInput
        style={styles.input}
        placeholder="Current password"
        value={currentPassword}
        onChangeText={setCurrentPassword}
        secureTextEntry
      />
      <TextInput
        style={styles.input}
        placeholder="New password, at least 12 characters"
        value={newPassword}
        onChangeText={setNewPassword}
        secureTextEntry
      />
      <TextInput
        style={styles.input}
        placeholder="New password again"
        value={repeated}
        onChangeText={setRepeated}
        secureTextEntry
      />
      <Pressable style={styles.button} onPress={submit} disabled={isLoading}>
        <Text>Change password</Text>
      </Pressable>
      {notice && <Text style={notice.failed ? styles.failed : styles.done}>{notice.text}</Text>}
    </ScrollView>
  );
}

const styles = StyleSheet.create({
  root: { padding: 16, gap: 12, maxWidth: 420, width: '100%', alignSelf: 'center' },
  title: { fontSize: 20, fontWeight: '600' },
  input: { borderWidth: 1, borderColor: '#ccc', borderRadius: 4, padding: 8 },
  button: { borderWidth: 1, borderColor: '#ccc', borderRadius: 4, padding: 10, alignItems: 'center' },
  failed: { color: '#b00020' },
  done: { color: '#0a7d32' },
});
