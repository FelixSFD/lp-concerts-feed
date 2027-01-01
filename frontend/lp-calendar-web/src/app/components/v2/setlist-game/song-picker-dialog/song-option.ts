/** Catalog item which can be predicted. Song and mashup IDs can overlap, so the type is required. */
export interface PredictedItem {
  type: 'song' | 'mashup';
  id: number;
}

/** Entry in the song selection */
export interface SongOption extends PredictedItem {
  /** Unique value of the option across songs and mashups */
  key: string;
  title: string;
  acronym?: string | null;
  albumTitle?: string | null;
  /** Titles and acronyms of the songs in a mashup, so it can be found by them */
  searchText?: string;
  /** Titles of the songs in a mashup */
  subtitle?: string;
  /** IDs of all songs which are played with this option */
  songIds: number[];
}

export interface SongOptionGroup {
  label: string;
  items: SongOption[];
}
