# MATO Continued

MATO Continued is a desktop application for measuring structures in
microscope images and analyzing chromosome sets. Use it to calibrate a
micrograph, trace chromosome arms, build a karyogram from the original
photographs and compare it with an ideogram of the measured arm lengths.

## Installation
1. [Download for Windows](https://github.com/Twydir1762/MATO-Continued/releases).
2. Extract the ZIP archive and run `MATO.exe`.

## Capabilities

- **Calibrate and measure.** Set an image scale to report measurements in
  physical units. In Standard mode, measure lengths, areas, and angles,
  count objects, and sample colors.
- **Trace chromosome arms.** Measure each arm with a line or polyline.
  Move, insert, or delete points after measuring. Zoom around the cursor
  and use Shift to snap a segment horizontally or vertically.
- **Build karyograms from the original image.** Select individual
  chromosomes with a lasso or brush mask. When both arms are traced,
  the cutout is oriented with the short arm at the top. Arrange groups
  across a configurable number of rows and switch between color and grayscale.
- **Review chromosome groups and measurements.** Group chromosomes by
  measured length and arm proportions, then swap their positions by dragging
  them in the ideogram or karyogram. Review individual measurements, group
  averages, and karyotype statistics in the analysis report.
- **Save projects and export results.** Save measurements, grouping, and
  masks in a `.karyo` file for later editing. Keep the linked source image
  with the project. Export ideograms and karyograms as PNG and save the
  analysis report separately.

## Credits and license

Fork of [sculab/MATO](https://github.com/sculab/MATO).\
For research citations, see [Liu et al. (2023)](https://doi.org/10.59717/j.xinn-life.2023.100010).

Distributed under the [MIT License](./LICENSE).