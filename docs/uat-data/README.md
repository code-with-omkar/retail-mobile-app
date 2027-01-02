# UAT data: what the client fills in

Open each `.csv` file in Excel, fill it under the first line and save it as **CSV UTF-8**, so Marathi stays readable.
**Needed by 11 December.** Do not put passwords in any file. Filled files hold personal details: keep them out of source control
(save them as `*.filled.csv`, which git ignores) and share them privately.

| File | One line for | How it is loaded |
| --- | --- | --- |
| `stores.csv` | each store | Portal, **Stores**, New store |
| `products.csv` | each product | Portal, **Catalog**, bulk upload (this file's columns match; up to 500 lines) |
| Product photos | each product, named by its SKU, JPEG or PNG up to 2 MB | Portal, **Catalog** |
| `stock.csv` | each product size sold in each store | Portal, **Stock** |
| `staff.csv` | each administrator, store manager, store staff member and delivery partner | Portal, **Users** (a temporary password is shown once) |
| `testers.csv` | each of the 4 or 5 testers | For planning only |

## Columns

- `category` must be the name of a category that exists in the portal; create categories first.
- `price` and `mrp` are in rupees. `mrp` may be empty, otherwise at least the price.
- `latitude` and `longitude`: the store's position, from a map. `delivery_radius_km`: how far it delivers.
- `role`: `Admin`, `StoreStaff` or `DeliveryPartner`. `staff_category` (store staff only): `StoreManager` or `StoreEmployee`.
- `stores`: store codes separated by `;`. A delivery partner works for one store.
- `sells_here`: yes or no. `store_price`: only when the store's price differs from the shared price.

## Loading order on the UAT server

1. Create the first administrator (`deploy/iis/README.md`) and sign in.
2. Categories, then products and photos.
3. Stores.
4. Staff and delivery partners.
5. Stock and prices for each store.
6. Switch off the sample accounts: set `Bootstrap__SampleAccounts__Disable=true` and restart the API. It acts only when your own
   administrator can sign in.
7. Remove the sample stores and products that you are not using: close each sample store under **Stores** and switch off sample products in
   **Catalog**. This is done by hand, so a sample entry you have reused is never switched off by mistake.
