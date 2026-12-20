// PSX cube sky: samples the 6-face cubemap with nearest filtering, so there is no pole pinch and no blur.
shader_type sky;
uniform samplerCube sky_cube : source_color, filter_nearest;
void sky() {
	COLOR = texture(sky_cube, EYEDIR).rgb;
}
