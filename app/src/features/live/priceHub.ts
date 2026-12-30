import { HubConnectionBuilder, type HubConnection } from '@microsoft/signalr';

export type PriceHub = Pick<
  HubConnection,
  'state' | 'start' | 'stop' | 'invoke' | 'on' | 'onreconnecting' | 'onreconnected' | 'onclose'
>;

export type CreatePriceHub = (getToken: () => string) => PriceHub;

export const createPriceHub: CreatePriceHub = (getToken) =>
  new HubConnectionBuilder()
    .withUrl(`${process.env.EXPO_PUBLIC_API_URL ?? ''}/hubs/price`, { accessTokenFactory: getToken })
    .withAutomaticReconnect()
    .build();
