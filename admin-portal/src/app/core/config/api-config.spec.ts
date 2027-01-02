import { LOCAL_API_URL, resolveApiBaseUrl } from './api-config';

const local = { hostname: 'localhost', origin: 'http://localhost:4200' };
const hosted = { hostname: 'portal.shop.in', origin: 'https://portal.shop.in' };

describe('the server address of the portal', () => {
  it('is the configured one, without a closing slash', () => {
    expect(resolveApiBaseUrl(' https://api.shop.in/api/ ', hosted)).toBe('https://api.shop.in/api');
    expect(resolveApiBaseUrl('http://10.0.0.5:5000/api', local)).toBe('http://10.0.0.5:5000/api');
    expect(resolveApiBaseUrl('/backend/api', hosted)).toBe('/backend/api');
  });

  it('is the local server on a developer computer when nothing is configured', () => {
    for (const nothing of [undefined, '', '   ']) expect(resolveApiBaseUrl(nothing, local)).toBe(LOCAL_API_URL);
    expect(resolveApiBaseUrl('', { hostname: '127.0.0.1', origin: 'http://127.0.0.1:4200' })).toBe(LOCAL_API_URL);
  });

  it('is the portal own site anywhere else, never localhost', () => {
    expect(resolveApiBaseUrl('', hosted)).toBe('https://portal.shop.in/api');
  });

  it('ignores an address it cannot use', () => {
    const complaint = vi.spyOn(console, 'error').mockImplementation(() => {});
    for (const wrong of ['api.shop.in', '//evil.example/api', 'javascript:alert(1)']) expect(resolveApiBaseUrl(wrong, hosted)).toBe('https://portal.shop.in/api');
    expect(complaint).toHaveBeenCalledTimes(3);
    complaint.mockRestore();
  });
});
