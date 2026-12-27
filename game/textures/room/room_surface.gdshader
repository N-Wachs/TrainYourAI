shader_type spatial;
// All objects of the garage. UV is in metres. COLOR.r = 1 on edges: paint is worn off there and shows what is below.

uniform sampler2D base_color : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D base_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D base_rough : filter_linear_mipmap, repeat_enable;
uniform sampler2D grime : filter_linear_mipmap, repeat_enable;
uniform vec3 tint : source_color = vec3(1.0);
uniform float base_size = 0.5;
uniform float metal = 0.0;
uniform float rough_scale = 1.0;
uniform float normal_strength = 1.0;
uniform float specular = 0.5;
uniform vec3 dirt_color : source_color = vec3(0.30, 0.26, 0.21);
uniform float dirt = 0.25;
// Paint chips: amount 0 to 1, what appears below
uniform float wear = 0.0;
uniform vec3 worn_color : source_color = vec3(0.42, 0.41, 0.40);
uniform float worn_metal = 0.9;
uniform float rust = 0.0;

void fragment() {
	vec3 spots = texture(grime, UV * 0.71).rgb;
	vec3 fine = texture(grime, UV * 2.9 + 0.43).rgb;
	vec2 uv = UV / base_size;
	vec3 color = texture(base_color, uv).rgb * tint * (0.90 + 0.20 * spots.b);
	float rough = texture(base_rough, uv).r * rough_scale;
	float metallic = metal;

	float edge = COLOR.r;
	float chip_limit = mix(0.86, 0.50, edge) + (1.0 - wear) * 0.40;
	float chip = smoothstep(chip_limit, chip_limit + 0.03, mix(fine.g, spots.g, 0.35) + edge * 0.02);
	float rust_limit = mix(0.90, 0.48, sqrt(rust));
	float rust_mask = smoothstep(rust_limit, rust_limit + 0.07, spots.g * 0.7 + fine.g * 0.3 + edge * 0.05) * step(0.001, rust);
	vec3 rust_tone = mix(vec3(0.10, 0.038, 0.014), vec3(0.24, 0.10, 0.036), fine.r);
	vec3 below = mix(worn_color, rust_tone, clamp(rust * 1.5 * fine.b + rust_mask, 0.0, 1.0));
	color = mix(color, below, chip);
	metallic = mix(metallic, worn_metal * (1.0 - rust_mask), chip);
	rough = mix(rough, 0.45, chip * 0.6);
	color = mix(color, rust_tone, rust_mask * (1.0 - chip) * 0.92);
	metallic *= 1.0 - rust_mask;
	rough = mix(rough, 0.9, rust_mask);

	// dust lies on top, dirt everywhere a little
	float up = clamp((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).y, 0.0, 1.0);
	float dust = clamp(dirt * (spots.r * 0.75 + fine.r * 0.35) + dirt * up * (0.25 + 0.35 * fine.r), 0.0, 0.85);
	color = mix(color, dirt_color, dust);
	metallic *= 1.0 - dust * 0.9;
	rough = mix(rough, 0.92, dust * 0.8);

	ALBEDO = color;
	METALLIC = metallic;
	ROUGHNESS = clamp(rough, 0.05, 1.0);
	NORMAL_MAP = texture(base_normal, uv).rgb;
	NORMAL_MAP_DEPTH = normal_strength;
	SPECULAR = specular;
}
