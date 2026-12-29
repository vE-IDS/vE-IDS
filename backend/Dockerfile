FROM node:26-bookworm-slim
WORKDIR /app
RUN npm install -g pnpm@12.31.0
COPY package.json pnpm-lock.yaml pnpm-workspace.yaml ./
RUN pnpm install --frozen-lockfile
COPY src ./src
COPY drizzle ./drizzle
COPY drizzle.config.ts ./
CMD ["sh", "-c", "pnpm db:migrate && exec node src/index.ts"]
