import { useSelector } from 'react-redux';
import type { RootState } from '../store/aurumStore';

export const useAppSelector = useSelector.withTypes<RootState>();
