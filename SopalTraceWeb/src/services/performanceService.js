import apiClient from './apiClient';

/** Écran « Performance », en lecture seule. */
const performanceService = {
  /**
   * Indicateurs de la période : { indicateurs, serie, plusLentes, enErreur, plusDemandees, serveurs, sante, base, seuils, … }.
   * @param {'1h' | '24h' | '7j' | '30j'} periode
   */
  getTableau: (periode) => apiClient.get('/performance', { params: { periode } }).then(r => r.data)
};

export default performanceService;
