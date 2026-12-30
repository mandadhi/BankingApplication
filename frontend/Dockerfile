# syntax=docker/dockerfile:1
# Build context: frontend/   docker build -t banking-platform-web frontend

FROM node:24-alpine AS build
WORKDIR /web
COPY package.json package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY . .
# "production" uses OIDC mode (no development-token sign-in). docker-compose passes "development" for local use.
ARG BUILD_MODE=production
RUN npx tsc -b && npx vite build --mode "${BUILD_MODE}"

FROM nginxinc/nginx-unprivileged:stable-alpine AS runtime
COPY nginx/default.conf /etc/nginx/conf.d/default.conf
COPY --from=build /web/dist /usr/share/nginx/html
EXPOSE 8080
USER 101
