# The web app's container (D-41). Build context is app/, so the API's image doesn't change.
FROM node:24.24.0-alpine@sha256:deb5d6677935319519001805859a80efb24b45a7e9e291f574809f3b938eba6f AS build
WORKDIR /app

# Install against the lock file alone, so a source-only edit reuses the cached layer.
COPY package.json pnpm-lock.yaml ./
RUN npm install -g pnpm@12.31.0 && pnpm install --frozen-lockfile

COPY . .
RUN pnpm exec expo export --platform web

FROM nginx:1.29.8-alpine@sha256:5616878291a2eed594aee8db4dade5878cf7edcb475e59193904b198d9b830de AS final
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 80
