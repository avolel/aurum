import { Redirect, Slot } from 'expo-router';
import { useAppSelector } from '../../src/hooks/useAppSelector';

export default function SignedInLayout() {
  const token = useAppSelector((state) => state.auth.token);
  if (!token) return <Redirect href="/sign-in" />;
  return <Slot />;
}
