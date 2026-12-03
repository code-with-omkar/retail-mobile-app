export interface CatalogueCategory { id: string; name: string; parentCategoryId: string | null; isActive: boolean; productCount?: number; imageUrl?: string | null; storeId?: string | null; }
export interface CatalogueVariant { id: string; sku: string; label: string; price: number; mrp: number | null; sortOrder: number; isDefault: boolean; isActive: boolean; }
export interface CatalogueProduct { id: string; name: string; description: string; categoryId: string; categoryName: string; unitOfMeasure: string; imageUrl: string | null; isActive: boolean; variants: CatalogueVariant[]; storeId?: string | null; }
export interface CatalogueProductPage { items: CatalogueProduct[]; totalCount: number; }
export interface StockLine { productId: string; productName: string; variantId: string; variantLabel: string; carried: boolean; available: number; reorderThreshold: number; priceOverride?: number | null; basePrice?: number; mrp?: number | null; categoryId?: string; imageUrl?: string | null; productStoreId?: string | null; }
export interface StockLines { items: StockLine[]; totalCount: number; }

/** One size of a product, with this store's stock when a store is chosen. */
export interface CatalogueSize {
  variantId: string; size: string;
  /** The price in the box: the store's own price, or the shared price when no store is chosen. */
  price: number | null; sharedPrice: number;
  carried: boolean; stock: number; reorderThreshold: number;
  variant?: CatalogueVariant;
  /** Changed on screen and not saved yet. */
  edited?: boolean;
}

/** One line of the list: a product and its sizes; `pick` is the size shown. */
export interface CatalogueRow { productId: string; name: string; imageUrl: string | null; own: boolean; sizes: CatalogueSize[]; pick: string; }

export interface CategoryBranch { category: CatalogueCategory; subs: CatalogueCategory[]; }

/** Top-level categories (A to Z), each with its sub-categories (A to Z). One whose parent is missing is shown as top level. */
export function branches(all: CatalogueCategory[]): CategoryBranch[] {
  const byName = (a: CatalogueCategory, b: CatalogueCategory) => a.name.localeCompare(b.name);
  const ids = new Set(all.map(c => c.id));
  return all.filter(c => !c.parentCategoryId || !ids.has(c.parentCategoryId)).sort(byName)
    .map(category => ({ category, subs: all.filter(c => c.parentCategoryId === category.id).sort(byName) }));
}

/** A product code nobody has to think about. */
export const newSku = () => 'P-' + Date.now().toString(36).toUpperCase() + '-' + Math.random().toString(36).slice(2, 6).toUpperCase();

/** Pictures are saved as paths on the API (/media/...); anything else is used as it is. */
export const mediaUrl = (base: string, url: string | null | undefined): string => (url && url.startsWith('/') ? base.replace(/\/api\/?$/, '') + url : url ?? '');
