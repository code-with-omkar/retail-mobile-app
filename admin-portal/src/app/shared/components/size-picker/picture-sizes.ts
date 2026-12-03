/** The ready sizes for offer and ad pictures, animations and videos. The same keys as the server's PictureShapes. */
export interface PictureSize { key: string; name: string; pixels: string; ratio: string; use: string; }

export const PICTURE_SIZES: PictureSize[] = [
  { key: 'wide', name: 'Wide', pixels: '1080 × 360', ratio: '3 / 1', use: '3:1' },
  { key: 'banner', name: 'Banner', pixels: '1080 × 540', ratio: '2 / 1', use: '2:1' },
  { key: 'square', name: 'Square', pixels: '1080 × 1080', ratio: '1 / 1', use: '1:1' },
  { key: 'tall', name: 'Tall', pixels: '1080 × 1350', ratio: '4 / 5', use: '4:5' },
];

/** The size for a key; an empty or unknown key gives the fallback (offers: banner, ads: wide). */
export const sizeOf = (key: string | null | undefined, fallback: 'banner' | 'wide' = 'banner'): PictureSize =>
  PICTURE_SIZES.find(s => s.key === key) ?? PICTURE_SIZES.find(s => s.key === fallback)!;

export const sizeHint = (key: string | null | undefined, fallback: 'banner' | 'wide' = 'banner'): string => {
  const s = sizeOf(key, fallback);
  return `${s.pixels} (${s.use})`;
};
