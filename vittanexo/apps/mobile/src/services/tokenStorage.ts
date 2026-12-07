import { Platform } from 'react-native';
import * as SecureStore from 'expo-secure-store';

// Android e iOS: Expo SecureStore (Keychain/Keystore).
// Navegador (Expo web, só para demonstração): o SecureStore não existe na web, e a regra do
// projeto proíbe tokens em localStorage/AsyncStorage. Os valores ficam apenas em memória,
// então a sessão termina ao recarregar a página.
const memory = new Map<string, string>();
const isWeb = Platform.OS === 'web';

export const tokenStorage = {
  async getItem(key: string): Promise<string | null> {
    return isWeb ? memory.get(key) ?? null : SecureStore.getItemAsync(key);
  },
  async setItem(key: string, value: string): Promise<void> {
    if (isWeb) memory.set(key, value);
    else await SecureStore.setItemAsync(key, value);
  },
  async removeItem(key: string): Promise<void> {
    if (isWeb) memory.delete(key);
    else await SecureStore.deleteItemAsync(key);
  },
};
