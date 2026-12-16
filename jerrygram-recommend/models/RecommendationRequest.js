import { ValidationError } from './ValidationError.js';
import { APP_CONFIG } from '../config/app.js';

export class RecommendationRequest {
  constructor({ userId, limit = APP_CONFIG.maxRecommendations }) {
    this.userId = userId;
    this.limit = Math.min(limit, 50); // Cap at 50
  }

  static fromQuery(query) {
    return new RecommendationRequest({
      userId: query.userId,
      limit: query.limit === undefined ? undefined : Number(query.limit)
    });
  }

  validate() {
    if (!this.userId) {
      throw new ValidationError('userId is required');
    }

    if (typeof this.userId !== 'string') {
      throw new ValidationError('userId must be a string');
    }

    if (!this.userId.trim()) {
      throw new ValidationError('userId cannot be empty');
    }

    if (!Number.isInteger(this.limit) || this.limit < 1) {
      throw new ValidationError('limit must be at least 1');
    }

    return true;
  }
}
