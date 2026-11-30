# Deploying the admin portal

One build serves every environment. The server address is set on the server.

1. Build: in `admin-portal`, run `npm ci` and then `npx ng build --configuration production`.
2. Copy everything in `admin-portal/dist/admin-portal/browser` to the site folder, and copy `deploy/portal/web.config` next to `index.html`.
3. Set the server address:
   `.\deploy\portal\Set-PortalApiAddress.ps1 -SiteRoot <site folder> -ApiBaseUrl https://api.example.com/api`
4. On the API, list the portal's address in `Cors__AllowedOrigins__0` (for example `https://portal.example.com`, no path) and restart it.
5. Open the portal and sign in.

- Copying a new build replaces `app-config.js`: run step 3 again after every deployment.
- IIS needs the **URL Rewrite** module, so that reloading a screen works.
- If the portal and the API share one site, the address can be left empty: the portal then uses `/api`.
- To check which address is in use, open `<portal address>/app-config.js`.
