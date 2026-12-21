# The web app's container (D-41). Build context is app/, so the API's image doesn't change.
FROM node:24-alpine AS build
WORKDIR /app

# Install against the lock file alone, so a source-only edit reuses the cached layer.
COPY package.json package-lock.json ./
RUN npm ci

COPY . .
RUN npx expo export --platform web

FROM nginx:1.29-alpine AS final
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 80
