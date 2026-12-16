import { createClient } from 'redis';
import { APP_CONFIG } from './app.js';
import { logger } from '../middleware/logger.js';

export function createRedisClient() {
  const { url, password } = APP_CONFIG.redis;
  return createClient({
    url,
    password,
    disableOfflineQueue: true,
    socket: {
      connectTimeout: 1000,
      reconnectStrategy: retries => retries < 3 ? (retries + 1) * 100 : false
    }
  });
}

class RedisClient {
  async connect() {
    if (!APP_CONFIG.redis.enabled) return;
    try {
      this.client = createRedisClient();
      this.client.on('ready', () => logger.info('Redis cache ready'));
      this.client.on('error', () => logger.warn('Redis unavailable; using memory cache'));
      await this.client.connect();
    } catch {
      // Connection errors can contain the full URL, including credentials.
      logger.warn('Redis connection failed; using memory cache');
    }
  }

  async disconnect() {
    if (this.client?.isOpen) await this.client.close();
  }

  getClient() {
    return this.client;
  }

  isReady() {
    return this.client?.isReady === true;
  }
}

export const redisClient = new RedisClient();
