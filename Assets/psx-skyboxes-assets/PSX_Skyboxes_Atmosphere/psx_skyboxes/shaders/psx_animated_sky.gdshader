// PSX animated sky: your cubemap plus a scrolling painted cloud layer, twinkling stars and lightning flashes.
// Set cloud_amount / star_amount / lightning_rate to 0 to turn a layer off. All tones are posterised to stay PSX.
shader_type sky;
uniform samplerCube sky_cube : source_color, filter_nearest;
uniform vec3 cloud_color : source_color = vec3(1.0);
uniform float cloud_amount : hint_range(0.0, 1.0) = 0.35;
uniform float cloud_speed = 0.012;
uniform float cloud_scale = 2.4;
uniform float star_amount : hint_range(0.0, 1.0) = 0.0;
uniform float star_density = 0.012;
uniform float twinkle_speed = 3.0;
uniform float lightning_rate = 0.0;
uniform vec3 lightning_color : source_color = vec3(0.75, 0.82, 1.0);
uniform float posterize = 3.0;

float hash21(vec2 p) { p = fract(p * vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }
float hash31(vec3 p) { p = fract(p * vec3(0.1031, 0.1030, 0.0973)); p += dot(p, p.yxz + 33.33); return fract((p.x + p.y) * p.z); }
float vnoise(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash21(i), hash21(i + vec2(1, 0)), f.x), mix(hash21(i + vec2(0, 1)), hash21(i + vec2(1, 1)), f.x), f.y); }
float fbm(vec2 p) { float a = 0.5, s = 0.0; for (int i = 0; i < 4; i++) { s += a * vnoise(p); p = p * 2.03 + 7.1; a *= 0.5; } return s; }

void sky() {
	vec3 d = normalize(EYEDIR);
	vec3 base = texture(sky_cube, d).rgb;
	float lum = dot(base, vec3(0.3, 0.55, 0.15));
	vec3 col = base;
	float above = smoothstep(0.02, 0.25, d.y);
	float cloud = 0.0;
	if (cloud_amount > 0.0 && d.y > 0.0) {
		vec2 uv = d.xz / (d.y + 0.2) * cloud_scale + vec2(TIME * cloud_speed, TIME * cloud_speed * 0.4);
		float n = fbm(uv);
		cloud = smoothstep(1.0 - cloud_amount * 0.75 - 0.25, 1.0 - cloud_amount * 0.75, n) * above;
		cloud = floor(cloud * posterize + 0.5) / posterize;
		col = mix(col, cloud_color * (0.55 + 0.45 * n), cloud * 0.8);
	}
	if (star_amount > 0.0 && d.y > 0.0) {
		vec3 g = floor(d * 160.0);
		float h = hash31(g);
		float tw = 0.5 + 0.5 * sin(TIME * twinkle_speed + h * 40.0);
		float st = step(1.0 - star_density, h) * mix(0.35, 1.0, tw) * smoothstep(0.35, 0.05, lum) * (1.0 - cloud);
		col += vec3(1.0, 0.95, 0.85) * st * star_amount;
	}
	if (lightning_rate > 0.0) {
		float t = TIME * lightning_rate;
		float id = floor(t);
		float on = step(0.72, hash21(vec2(id, 3.0)));
		float f = fract(t);
		float flick = exp(-f * 9.0) * (0.6 + 0.4 * step(0.5, fract(f * 11.0)));
		col += lightning_color * on * flick * (0.18 + 0.5 * cloud) * above;
	}
	COLOR = col;
}
