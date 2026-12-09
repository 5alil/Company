# The SPA, built and served by nginx as an unprivileged user (round-2 A-09). Build context: frontend/.
#   docker build -f deploy/Dockerfile -t frontend .

FROM node:22-alpine AS build
WORKDIR /src
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
RUN npm run build

# nginx-unprivileged: runs as UID 101 on port 8080, pid file in /tmp; no root at any point.
FROM nginxinc/nginx-unprivileged:1.28-alpine AS final
COPY deploy/nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /src/dist /usr/share/nginx/html
EXPOSE 8080
USER 101
