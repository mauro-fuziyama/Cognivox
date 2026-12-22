FROM node:22-alpine AS build
WORKDIR /source
COPY web/softphone/package*.json ./
RUN npm install
COPY web/softphone/ ./
RUN npm run build

FROM nginx:stable-alpine
RUN apk add --no-cache openssl
COPY deploy/web/nginx.conf /etc/nginx/conf.d/default.conf
COPY --chmod=755 deploy/web/certificado.sh /docker-entrypoint.d/40-certificado.sh
COPY --from=build /source/dist /usr/share/nginx/html
