import { RecommendationRequest } from '../models/RecommendationRequest.js';
import { recommendPosts } from '../services/recommendService.js';
import { getCandidatePostsFromDb, getLikedCaptionsByUserId } from '../services/postRepository.js';
import { logger } from '../middleware/logger.js';
import { getHealthMetrics } from '../middleware/monitoring.js';
import { openai, recommendationMode } from '../config/openai.js';
import { hybridEmbeddingCache } from '../cache/hybridEmbeddingCache.js';

export const getRecommendations = async (req, res, next) => {
  try {
    const request = RecommendationRequest.fromQuery(req.query);
    request.validate();

    const [likedCaptions, candidates] = await Promise.all([
      openai ? getLikedCaptionsByUserId(request.userId) : [],
      getCandidatePostsFromDb()
    ]);

    if (!candidates.length) {
      logger.warn('No candidate posts found');
      return res.json([]);
    }

    if (!likedCaptions.length) {
      return res.json(candidates.slice(0, request.limit));
    }

    const recommended = await recommendPosts(likedCaptions, candidates, request.limit);
    
    res.json(recommended);

  } catch (error) {
    next(error);
  }
};

export const healthCheck = async (req, res) => {
  const metrics = getHealthMetrics();
  res.json({
    ...metrics,
    recommendationMode,
    cache: hybridEmbeddingCache.status(),
    version: '1.0.0',
    service: 'jerrygram-recommend'
  });
};
