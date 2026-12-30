import { Text } from 'react-native';
import type { ApiResponse } from '../../models/common/ApiResponse.model';
import type { CursorPage } from '../../models/common/CursorPage.model';
import type { PriceTickDto } from '../../models/prices/PriceTickDto.model';
import type { QuoteMessage } from '../../models/prices/PriceUpdate.model';

interface Props {
  pages: ApiResponse<CursorPage<PriceTickDto>>[] | undefined;
  live: QuoteMessage | null;
}

export default function PriceChart(_props: Props) {
  return <Text>The chart is on the web only for now.</Text>;
}
