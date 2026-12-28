import { useDispatch } from 'react-redux';
import type { AppDispatch } from '../store/aurumStore';

export const useAppDispatch = useDispatch.withTypes<AppDispatch>();
