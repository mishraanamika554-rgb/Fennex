import { SPHttpClient } from '@microsoft/sp-http';
import { WebPartContext } from '@microsoft/sp-webpart-base';

export interface ICustomListFormProps {
  description: string;
  isDarkTheme: boolean;
  environmentMessage: string;
  hasTeamsContext: boolean;
  userDisplayName: string;
  siteUrl: string;
  listName: string;
  spHttpClient: SPHttpClient;
  context: WebPartContext; // 👈 Yeh naya property add kar diya gaya hai PnPjs ke liye
}