// nbAF for the README: four buildings in a 2 × 2 grid (a set-back top, a pitched roof, an L), the whole nbAF
// window in view. The buildings clash as soon as they are added, and deleting two set-back storeys fixes it.
// See _nbAF.js; the 'line' layout there (three in a row, one growing) is kept as an alternative.
import { nbAF } from './_nbAF.js';

export default nbAF({ layout: 'grid', callout: true, fit: true, size: { width: 1040, height: 720 } });
