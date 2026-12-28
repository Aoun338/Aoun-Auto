# Image de production du site client (Next.js) : réservation, suivi de la voiture, fidélité.
# Construite par GitHub Actions (voir .github/workflows/deploiement.yml) pour serveur x86-64.
# Sur le serveur, Caddy envoie /api/* directement à l'API .NET et le reste à ce conteneur (deploy/Caddyfile).

FROM node:22-alpine AS dependances
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci --no-audit --no-fund

FROM node:22-alpine AS construction
WORKDIR /app
COPY --from=dependances /app/node_modules ./node_modules
COPY . .
# Les redirections de next.config.ts sont figées à la construction : /api/* vers le conteneur « api »
# (secours seulement, Caddy les envoie déjà à l'API).
ARG API_URL=http://api:8080
ENV API_URL=$API_URL \
    NEXT_TELEMETRY_DISABLED=1
RUN npm run build

FROM node:22-alpine
WORKDIR /app
# Fuseau de Tunis : Node le lit avec ses propres données ICU, sans paquet tzdata.
ENV NODE_ENV=production \
    NEXT_TELEMETRY_DISABLED=1 \
    PORT=3000 \
    HOSTNAME=0.0.0.0 \
    API_URL=http://api:8080 \
    TZ=Africa/Tunis
# Sortie « standalone » de Next.js : seulement ce qu'il faut pour tourner, sans node_modules complet.
COPY --from=construction --chown=node:node /app/.next/standalone ./
COPY --from=construction --chown=node:node /app/.next/static ./.next/static
COPY --from=construction --chown=node:node /app/public ./public
# Utilisateur sans droits d'administration, fourni par l'image Node.
USER node
EXPOSE 3000
CMD ["node", "server.js"]
