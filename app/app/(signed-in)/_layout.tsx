import { Link, Redirect, Slot } from 'expo-router';
import { Pressable, StyleSheet, Text, View } from 'react-native';
import { useGetCurrentUserQuery, useSignOutMutation } from '../../src/features/auth/authApi';
import { signedOut } from '../../src/features/auth/authSlice';
import { useAppDispatch } from '../../src/hooks/useAppDispatch';
import { useAppSelector } from '../../src/hooks/useAppSelector';
import Setup from '../../src/screens/Setup';

export default function SignedInLayout() {
  const dispatch = useAppDispatch();
  const token = useAppSelector((state) => state.auth.token);
  const { data, isError, refetch } = useGetCurrentUserQuery(undefined, { skip: !token });
  const [signOut] = useSignOutMutation();

  if (!token) return <Redirect href="/sign-in" />;

  const user = data?.data;
  const profile = user?.profile;
  const name = profile ? profile.displayName || `${profile.firstName} ${profile.lastName}` : user?.userName;
  const ready = user && !user.mustChangePassword;

  const onSignOut = async () => {
    await signOut();
    dispatch(signedOut());
  };

  return (
    <View style={styles.root}>
      <View style={styles.header}>
        <View style={styles.nav}>
          {ready && (
            <>
              <Link href="/dashboard" style={styles.navLink}>
                Dashboard
              </Link>
              <Link href="/explanations" style={styles.navLink}>
                Explanations
              </Link>
              <Link href="/macro" style={styles.navLink}>
                Economic figures
              </Link>
              <Link href="/account" style={styles.navLink}>
                Account
              </Link>
              {user?.role === 'Admin' && (
                <Link href="/users" style={styles.navLink}>
                  Users
                </Link>
              )}
            </>
          )}
        </View>
        <Text>{user ? `${name} · ${user.role}` : ''}</Text>
        <Pressable onPress={onSignOut}>
          <Text style={styles.signOut}>Sign out</Text>
        </Pressable>
      </View>
      {ready && <Slot />}
      {user?.mustChangePassword && <Setup profile={user.profile} />}
      {!user && !isError && <Text style={styles.message}>Loading your account…</Text>}
      {!user && isError && (
        <View style={styles.message}>
          <Text>Couldn't load your account.</Text>
          <Pressable onPress={refetch}>
            <Text style={styles.signOut}>Try again</Text>
          </Pressable>
        </View>
      )}
    </View>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1 },
  header: {
    flexDirection: 'row',
    justifyContent: 'space-between',
    padding: 12,
    borderBottomWidth: 1,
    borderBottomColor: '#ddd',
  },
  message: { padding: 16, gap: 8 },
  signOut: { color: '#0a58ca' },
  nav: { flexDirection: 'row', gap: 16 },
  navLink: { color: '#0a58ca', fontWeight: '600' },
});
