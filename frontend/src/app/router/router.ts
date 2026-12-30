import { createBrowserRouter } from 'react-router';
import { featureModules } from '../modules';
import { buildRoutes } from './routes';

export const router = createBrowserRouter(buildRoutes(featureModules));
