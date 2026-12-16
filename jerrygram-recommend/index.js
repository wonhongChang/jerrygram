import express from 'express';
import { APP_CONFIG } from './config/app.js';
import { recommendationMode } from './config/openai.js';
import { corsMiddleware } from './middleware/cors.js';
import { errorHandler, notFoundHandler } from './middleware/errorHandler.js';
import { requestLogger, logger } from './middleware/logger.js';
import { rateLimit, securityHeaders } from './middleware/security.js';
import { performanceMonitor } from './middleware/monitoring.js';
import { redisClient } from './config/redis.js';
import routes from './routes/index.js';

const app = express();

app.use(securityHeaders);
app.use(rateLimit(60000, 100));
app.use(performanceMonitor);
app.use(requestLogger);
app.use(corsMiddleware);
app.use(express.json({ limit: '1mb' }));
app.use(express.urlencoded({ extended: true, limit: '1mb' }));

app.use('/', routes);

app.use(notFoundHandler);
app.use(errorHandler);

async function startServer() {
  try {
    await redisClient.connect();

    app.listen(APP_CONFIG.port, () => {
      logger.info(`Recommendation service running on port ${APP_CONFIG.port}`);
      logger.info(recommendationMode === 'recent'
        ? 'OpenAI not configured; serving recent public posts without personalization'
        : 'Personalized recommendations configured; serving recent posts for users without liked captions');
      logger.info(`Embedding cache enabled: ${APP_CONFIG.enableCache}; Redis ready: ${redisClient.isReady()}`);
    });
  } catch {
    logger.error('Failed to start recommendation service');
    process.exit(1);
  }
}

async function shutdown(signal) {
  logger.info(`${signal} received, shutting down gracefully`);
  await redisClient.disconnect();
  process.exit(0);
}

process.on('SIGTERM', () => shutdown('SIGTERM'));
process.on('SIGINT', () => shutdown('SIGINT'));

startServer();
