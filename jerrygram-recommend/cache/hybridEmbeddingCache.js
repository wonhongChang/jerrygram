import { redisEmbeddingCache } from './redisEmbeddingCache.js';
import { embeddingCache as memoryCache } from './embeddingCache.js';
import { APP_CONFIG } from '../config/app.js';
import { redisClient } from '../config/redis.js';

class HybridEmbeddingCache {
  status() {
    const redisEnabled = APP_CONFIG.redis.enabled;
    const redisReady = redisEnabled && redisClient.isReady();
    const backend = !APP_CONFIG.enableCache ? 'disabled' : redisReady ? 'redis' : 'memory';
    return { backend, redisEnabled, redisReady };
  }

  async get(text) {
    return (await redisEmbeddingCache.get(text)) ?? memoryCache.get(text);
  }

  async set(text, embedding) {
    memoryCache.set(text, embedding);
    await redisEmbeddingCache.set(text, embedding);
  }

  async clear() {
    memoryCache.clear();
    await redisEmbeddingCache.clear();
  }

  async getStats() {
    if (redisClient.isReady()) return redisEmbeddingCache.getStats();
    return { size: memoryCache.size(), memory: 0 };
  }
}

export const hybridEmbeddingCache = new HybridEmbeddingCache();
