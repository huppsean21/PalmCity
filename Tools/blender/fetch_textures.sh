#!/bin/sh
# CC0 textures from Poly Haven (https://polyhaven.com/license) used by the storefront previews; not committed, fetched on demand
cd "$(dirname "$0")" && mkdir -p tex && for id in painted_plaster_wall concrete_floor_worn_001 red_brick_03 metal_plate laminate_floor_02; do
  [ -f tex/$id.jpg ] || curl -s -o tex/$id.jpg https://dl.polyhaven.org/file/ph-assets/Textures/jpg/1k/$id/${id}_diff_1k.jpg
done
