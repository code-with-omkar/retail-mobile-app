import { csvLine, parseCsv } from '../../shared/utils/csv';
import { CatalogueCategory, CatalogueProduct } from './catalogue.types';

export const IMPORT_COLUMNS = ['category', 'sub_category', 'product', 'size', 'price', 'mrp', 'stock', 'description'] as const;
export const IMPORT_MAX_ROWS = 500;

export interface ImportContext {
  categories: CatalogueCategory[];
  products: CatalogueProduct[];
  /** The chosen store, or empty when none (stock cannot be set then). */
  storeId: string;
  /** A manager may add only to their own products. */
  isAdmin: boolean;
}

export type ImportAction = 'new product' | 'new size' | 'stock only';

export interface ImportLine {
  line: number;
  category: string; subCategory: string; product: string; size: string; description: string;
  price: number | null; mrp: number | null; stock: number | null;
  action: ImportAction;
  productId?: string; variantId?: string;
  problems: string[];
}

export interface ImportPlan {
  lines: ImportLine[];
  /** Categories that do not exist yet, parents before their sub-categories: "Dairy" or "Dairy › Paneer". */
  newCategories: { name: string; parent: string }[];
}

const same = (a: string, b: string) => a.trim().toLowerCase() === b.trim().toLowerCase();

/** The category with this name under this parent name (empty parent = a main category). */
export function findCategory(categories: CatalogueCategory[], name: string, parent: string): CatalogueCategory | undefined {
  const top = parent ? categories.find(c => !c.parentCategoryId && same(c.name, parent)) : undefined;
  if (parent && !top) return undefined;
  return categories.find(c => (c.parentCategoryId ?? null) === (top?.id ?? null) && same(c.name, name));
}

/** The file to download and fill: one line per product size. The first mark lets Excel read Marathi. */
export function catalogueTemplate(): string {
  return '﻿' + [
    csvLine([...IMPORT_COLUMNS]),
    csvLine(['Dairy', 'Paneer', 'Sample paneer', '200 g', 90, 100, 12, 'Replace these sample lines with your products']),
    csvLine(['Dairy', 'Paneer', 'Sample paneer', '500 g', 210, '', 6, 'A second size of the same product']),
    csvLine(['Bakery', '', 'Sample bread', '400 g', 45, '', 20, 'Sub-category, MRP and description are optional']),
  ].join('\r\n') + '\r\n';
}

/** Reads the file and says, line by line, what will happen. Throws when the file itself cannot be used. */
export function planImport(text: string, context: ImportContext): ImportPlan {
  const [header, ...rows] = parseCsv(text);
  if (!header) throw new Error('The file is empty.');
  const names = header.map(h => h.trim().toLowerCase().replace(/[\s-]+/g, '_'));
  const missing = ['category', 'product', 'size', 'price'].filter(c => !names.includes(c));
  if (missing.length) throw new Error('The first line must name the columns. Missing: ' + missing.join(', ') + '.');
  if (!rows.length) throw new Error('The file has no products under the column names.');
  if (rows.length > IMPORT_MAX_ROWS) throw new Error(`Upload at most ${IMPORT_MAX_ROWS} lines at a time.`);

  const newCategories: ImportPlan['newCategories'] = [];
  const need = (name: string, parent: string) => {
    if (!findCategory(context.categories, name, parent) && !newCategories.some(c => same(c.name, name) && same(c.parent, parent))) newCategories.push({ name, parent });
  };
  const seen = new Set<string>();

  const lines = rows.map((cells, index): ImportLine => {
    const value = (column: string) => (cells[names.indexOf(column)] ?? '').trim();
    const number = (column: string) => (value(column) === '' ? null : Number(value(column)));
    const category = value('category'), subCategory = value('sub_category'), product = value('product'), size = value('size');
    const price = number('price'), mrp = number('mrp'), stock = number('stock');
    const problems: string[] = [];
    if (!category) problems.push('Category is missing');
    else if (category.length > 60 || subCategory.length > 60) problems.push('Category names can be up to 60 letters');
    if (!product) problems.push('Product is missing');
    else if (product.length > 160) problems.push('Product name is longer than 160');
    if (!size) problems.push('Size is missing');
    else if (size.length > 32) problems.push('Size is longer than 32');
    if (price !== null && (!(price > 0) || price > 100000)) problems.push('Price must be a number from 1 to 1,00,000');
    if (mrp !== null && (!(mrp > 0) || (price !== null && mrp < price))) problems.push('MRP must be empty or at least the price');
    if (stock !== null && (!Number.isInteger(stock) || stock < 0 || stock > 100000)) problems.push('Stock must be a whole number');

    const key = [category, subCategory, product, size].join('|').toLowerCase();
    if (seen.has(key)) problems.push('This product and size is already in the file');
    seen.add(key);

    const home = category ? findCategory(context.categories, subCategory || category, subCategory ? category : '') : undefined;
    const existing = home ? context.products.find(p => p.categoryId === home.id && same(p.name, product)) : undefined;
    const variant = existing?.variants.find(v => same(v.label, size));
    const action: ImportAction = variant ? 'stock only' : existing ? 'new size' : 'new product';

    if (action !== 'stock only' && price === null) problems.push('Price is missing');
    if (action === 'new size' && !context.isAdmin && existing!.storeId !== context.storeId) problems.push('This is a shared product: only an administrator can add a size');
    if (action === 'stock only' && (!context.storeId || (stock === null && price === null))) problems.push(context.storeId ? 'Already there: give a stock or price to change' : 'Already there: choose a store to set its stock');
    if (stock !== null && !context.storeId) problems.push('Choose a store to set stock');

    if (!problems.length) {
      need(category, '');
      if (subCategory) need(subCategory, category);
    }
    return { line: index + 2, category, subCategory, product, size, description: value('description'), price, mrp, stock, action, productId: existing?.id, variantId: variant?.id, problems };
  });

  return { lines, newCategories: newCategories.sort((a, b) => Number(!!a.parent) - Number(!!b.parent)) };
}
