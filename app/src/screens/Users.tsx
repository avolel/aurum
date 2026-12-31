import { useState } from 'react';
import { Pressable, ScrollView, StyleSheet, Text, TextInput, View } from 'react-native';
import { useGetCurrentUserQuery } from '../features/auth/authApi';
import {
  useCreateUserMutation,
  useGetUsersQuery,
  useSetUserPasswordMutation,
  useSetUserStatusMutation,
  useSignOutEveryoneElseMutation,
} from '../features/users/usersApi';
import type { ApiResponse } from '../models/common/ApiResponse.model';
import type { UserRole } from '../models/users/UserDto.model';

export default function Users() {
  const { data: me } = useGetCurrentUserQuery();
  const isAdmin = me?.data?.role === 'Admin';
  const { data, isLoading, isError } = useGetUsersQuery(undefined, { skip: !isAdmin });
  const [setStatus] = useSetUserStatusMutation();
  const [setPassword] = useSetUserPasswordMutation();
  const [signOutEveryoneElse] = useSignOutEveryoneElseMutation();
  const [createUser, { isLoading: isCreating }] = useCreateUserMutation();
  const [newUserName, setNewUserName] = useState('');
  const [newUserPassword, setNewUserPassword] = useState('');
  const [newUserRole, setNewUserRole] = useState<UserRole>('User');
  const [passwordFor, setPasswordFor] = useState<number | null>(null);
  const [newPassword, setNewPassword] = useState('');
  const [deactivateFor, setDeactivateFor] = useState<number | null>(null);
  const [notice, setNotice] = useState<{ text: string; failed: boolean } | null>(null);

  if (me && !isAdmin) return <Text style={[styles.root, styles.muted]}>Only an Admin can manage users.</Text>;

  const show = (result: { error?: unknown }, doneText: string) => {
    if (!result.error) {
      setNotice({ text: doneText, failed: false });
      return;
    }
    const body = (result.error as { data?: ApiResponse<unknown> }).data;
    const fieldError = body?.errors ? Object.values(body.errors)[0]?.[0] : undefined;
    setNotice({ text: fieldError ?? body?.message ?? 'That didn’t work. Try again.', failed: true });
  };

  const users = data?.data ?? [];

  return (
    <ScrollView contentContainerStyle={styles.root}>
      <Text style={styles.title}>Users</Text>

      <View style={styles.row}>
        <Text style={styles.name}>New user</Text>
        <View style={styles.actions}>
          <TextInput
            style={styles.input}
            placeholder="User name"
            value={newUserName}
            onChangeText={setNewUserName}
            autoCapitalize="none"
          />
          <TextInput
            style={styles.input}
            placeholder="Temporary password, at least 12 characters"
            value={newUserPassword}
            onChangeText={setNewUserPassword}
            secureTextEntry
          />
        </View>
        <View style={styles.actions}>
          {(['User', 'Admin'] as const).map((role) => (
            <Pressable
              key={role}
              style={[styles.button, newUserRole === role && styles.selected]}
              onPress={() => setNewUserRole(role)}
            >
              <Text style={newUserRole === role ? styles.selectedText : undefined}>{role}</Text>
            </Pressable>
          ))}
          <Pressable
            style={styles.button}
            disabled={isCreating}
            onPress={async () => {
              const result = await createUser({ userName: newUserName, password: newUserPassword, role: newUserRole });
              show(result, `${newUserName.trim()} is created as ${newUserRole === 'Admin' ? 'an Admin' : 'a User'}. They choose their own password when they first sign in.`);
              if (!result.error) {
                setNewUserName('');
                setNewUserPassword('');
                setNewUserRole('User');
              }
            }}
          >
            <Text>Create</Text>
          </Pressable>
        </View>
      </View>

      <Pressable
        style={styles.button}
        onPress={async () =>
          show(await signOutEveryoneElse(), 'Everyone else is signed out. This session stays signed in.')
        }
      >
        <Text>Sign out everyone else</Text>
      </Pressable>

      {notice && <Text style={notice.failed ? styles.failed : styles.done}>{notice.text}</Text>}
      {isLoading && <Text style={styles.muted}>Loading users…</Text>}
      {isError && <Text style={styles.failed}>Couldn't load the users.</Text>}

      {users.map((user) => (
        <View key={user.id} style={styles.row}>
          <View style={styles.rowTop}>
            <Text style={styles.name}>
              {user.userName} · {user.role}
            </Text>
            <Text style={user.status === 'Active' ? styles.muted : styles.failed}>{user.status}</Text>
          </View>
          {user.profile && (
            <Text>
              {user.profile.firstName} {user.profile.lastName}
              {user.profile.email && ` · ${user.profile.email}`}
            </Text>
          )}
          <Text style={styles.muted}>Since {new Date(user.createdAt).toLocaleDateString()}</Text>

          {user.id === me?.data?.id && <Text style={styles.muted}>This is you.</Text>}

          {user.id !== me?.data?.id && (
            <View style={styles.actions}>
              {user.status === 'Active' && (
                <Pressable
                  style={styles.button}
                  onPress={async () =>
                    show(await setStatus({ id: user.id, status: 'Locked' }), `${user.userName} is locked and signed out.`)
                  }
                >
                  <Text>Lock</Text>
                </Pressable>
              )}
              {user.status === 'Locked' && (
                <Pressable
                  style={styles.button}
                  onPress={async () =>
                    show(await setStatus({ id: user.id, status: 'Active' }), `${user.userName} is unlocked.`)
                  }
                >
                  <Text>Unlock</Text>
                </Pressable>
              )}
              {user.status === 'Deactivated' && (
                <Pressable
                  style={styles.button}
                  onPress={async () =>
                    show(
                      await setStatus({ id: user.id, status: 'Active' }),
                      `${user.userName} is reactivated. Their password is unchanged.`,
                    )
                  }
                >
                  <Text>Reactivate</Text>
                </Pressable>
              )}
              <Pressable
                style={styles.button}
                onPress={() => {
                  setPasswordFor(passwordFor === user.id ? null : user.id);
                  setNewPassword('');
                }}
              >
                <Text>Change password</Text>
              </Pressable>
              {user.status !== 'Deactivated' && (
                <Pressable style={styles.button} onPress={() => setDeactivateFor(user.id)}>
                  <Text style={styles.failed}>Deactivate</Text>
                </Pressable>
              )}
            </View>
          )}

          {passwordFor === user.id && (
            <View style={styles.actions}>
              <TextInput
                style={styles.input}
                placeholder="Temporary password, at least 12 characters"
                value={newPassword}
                onChangeText={setNewPassword}
                secureTextEntry
              />
              <Pressable
                style={styles.button}
                onPress={async () => {
                  const result = await setPassword({ id: user.id, newPassword });
                  show(result, `${user.userName}'s password is changed, and their sessions are ended. They choose a new one when they next sign in.`);
                  if (!result.error) {
                    setPasswordFor(null);
                    setNewPassword('');
                  }
                }}
              >
                <Text>Save</Text>
              </Pressable>
            </View>
          )}

          {deactivateFor === user.id && (
            <View style={styles.confirm}>
              <Text>Deactivate {user.userName}? They can't sign in until an Admin reactivates them.</Text>
              <View style={styles.actions}>
                <Pressable
                  style={styles.button}
                  onPress={async () => {
                    setDeactivateFor(null);
                    show(
                      await setStatus({ id: user.id, status: 'Deactivated' }),
                      `${user.userName} is deactivated.`,
                    );
                  }}
                >
                  <Text style={styles.failed}>Yes, deactivate</Text>
                </Pressable>
                <Pressable style={styles.button} onPress={() => setDeactivateFor(null)}>
                  <Text>Keep the account</Text>
                </Pressable>
              </View>
            </View>
          )}
        </View>
      ))}
    </ScrollView>
  );
}

const styles = StyleSheet.create({
  root: { padding: 16, gap: 12, maxWidth: 720, width: '100%', alignSelf: 'center' },
  title: { fontSize: 20, fontWeight: '600' },
  row: { borderWidth: 1, borderColor: '#ddd', borderRadius: 4, padding: 12, gap: 6 },
  rowTop: { flexDirection: 'row', justifyContent: 'space-between' },
  name: { fontWeight: '600' },
  actions: { flexDirection: 'row', flexWrap: 'wrap', gap: 8, alignItems: 'center' },
  button: {
    borderWidth: 1,
    borderColor: '#ccc',
    borderRadius: 4,
    paddingVertical: 4,
    paddingHorizontal: 10,
    alignSelf: 'flex-start',
  },
  selected: { backgroundColor: '#111', borderColor: '#111' },
  selectedText: { color: '#fff' },
  input: { borderWidth: 1, borderColor: '#ccc', borderRadius: 4, padding: 6, minWidth: 260 },
  confirm: { backgroundColor: '#fdecee', padding: 8, borderRadius: 4, gap: 6 },
  muted: { color: '#666' },
  failed: { color: '#b00020' },
  done: { color: '#0a7d32' },
});
