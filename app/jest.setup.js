// Node's Request needs an absolute address.
process.env.EXPO_PUBLIC_API_URL = 'http://localhost:8080';

// Jest's Node environment has fetch but no localStorage; jsdom has localStorage but no fetch.
if (!('localStorage' in globalThis)) {
  const saved = new Map();
  globalThis.localStorage = {
    getItem: (key) => (saved.has(key) ? saved.get(key) : null),
    setItem: (key, value) => saved.set(key, String(value)),
    removeItem: (key) => saved.delete(key),
    clear: () => saved.clear(),
  };
}
