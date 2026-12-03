/// The ready picture sizes an offer or ad can have (the server's PictureShapes), as width divided by height.
double? pictureRatio(String? shape) => switch (shape) {
  'wide' => 3,
  'banner' => 2,
  'square' => 1,
  'tall' => .8,
  _ => null,
};
