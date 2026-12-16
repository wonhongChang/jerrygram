import OpenAI from 'openai';
import dotenv from 'dotenv';

dotenv.config();

const apiKey = process.env.OPENAI_API_KEY?.trim();
export const openai = apiKey ? new OpenAI({ apiKey }) : null;
export const recommendationMode = openai ? 'personalized' : 'recent';

export const EMBEDDING_CONFIG = {
  model: 'text-embedding-3-small',
  maxTokens: 8191,
  dimensions: 1536
};
