shader_type spatial;
// Walls, floor and ceiling. UV is in metres. A mask for the whole surface decides where stains, holes, cracks and dirt are,
// so the small tiling textures never look repeated.

uniform sampler2D base_color : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D base_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D base_rough : filter_linear_mipmap, repeat_enable;
uniform sampler2D under_color : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D under_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D mask : filter_linear_mipmap, repeat_disable;
uniform sampler2D grime : filter_linear_mipmap, repeat_enable;
uniform vec2 surface_size = vec2(6.0, 2.7);
uniform float base_size = 2.4;
uniform float under_size = 1.0;
uniform vec3 tint : source_color = vec3(1.0);
uniform bool is_floor = false;
// Joints of the floor in metres: place of the one along the room, distance of the ones across counted from the door
uniform float joint_x = 3.0;
uniform float joint_every = 2.34;
// Paint on the floor: 0 = bare concrete, 1 = completely covered
uniform float coat = 0.0;
uniform vec3 coat_color : source_color = vec3(0.55, 0.57, 0.59);
// Old oil paint on the lower part of the walls
uniform float band_height = 1.12;
uniform vec3 band_color : source_color = vec3(0.42, 0.47, 0.44);
uniform vec3 dirt_color : source_color = vec3(0.27, 0.23, 0.18);
uniform float normal_strength = 1.0;

void fragment() {
	// The export turns the vertical axis around: metres.y counts from the floor again.
	vec2 metres = vec2(UV.x, 1.0 - UV.y);
	vec2 place = vec2(metres.x / surface_size.x, 1.0 - metres.y / surface_size.y);
	vec4 marks = texture(mask, place);
	vec3 large = texture(grime, UV * 0.23).rgb;
	vec3 fine = texture(grime, UV * 1.37 + 0.31).rgb;

	// Two different scales and turned directions hide the repetition of the base.
	vec2 first_uv = UV / base_size;
	vec2 second_uv = vec2(UV.y, -UV.x) / (base_size * 1.63) + 0.37;
	float blend = smoothstep(0.35, 0.65, large.b);
	vec3 color = mix(texture(base_color, first_uv).rgb, texture(base_color, second_uv).rgb, blend) * tint;
	vec3 normal = mix(texture(base_normal, first_uv).rgb, texture(base_normal, second_uv).rgb, blend);
	float rough = mix(texture(base_rough, first_uv).r, texture(base_rough, second_uv).r, blend);
	float hole = 0.0;
	float occlusion = 1.0;

	if (is_floor) {
		// floor paint, worn off a bit where people walk
		float covered = coat * (1.0 - smoothstep(0.80, 0.86, mix(fine.g, large.g, 0.4) + 0.16 * marks.g));
		color = mix(color, coat_color * (0.92 + 0.14 * large.b), covered);
		normal = mix(normal, vec3(0.5, 0.5, 1.0), covered * 0.75);
		rough = mix(rough, 0.34 + 0.22 * fine.r, covered);
		float oil = smoothstep(0.02, 0.9, marks.r + (fine.r - 0.4) * 0.12 * step(0.02, marks.r));
		color *= mix(1.0, 1.16, marks.g * (0.6 + 0.4 * fine.b));
		color = mix(color, dirt_color * 0.75, clamp(marks.a * (0.55 + 0.9 * fine.r), 0.0, 0.85) * 0.75);
		color = mix(color, vec3(0.016, 0.013, 0.010), oil * 0.88);
		rough = mix(rough + 0.10 * marks.a, 0.30 + 0.25 * fine.r, oil * 0.9);
		rough -= marks.g * 0.10;
		// joints every 2 m across and along the middle
		vec2 joint_distance = abs(vec2(metres.x - joint_x, mod(metres.y + joint_every * 0.5, joint_every) - joint_every * 0.5));
		float joint = 1.0 - smoothstep(0.0025, 0.0050, min(joint_distance.x, joint_distance.y));
		float joint_edge = 1.0 - smoothstep(0.0, 0.035, min(joint_distance.x, joint_distance.y) + (fine.r - 0.4) * 0.03);
		color = mix(color, dirt_color * 0.45, joint_edge * 0.35);
		color = mix(color, vec3(0.012), joint * 0.92);
		occlusion = 1.0 - joint * 0.8;
	} else {
		// lower paint, chipped at its upper border
		float border = band_height + (fine.g - 0.5) * 0.030 + (large.g - 0.5) * 0.02;
		float band = 1.0 - smoothstep(border - 0.002, border + 0.002, metres.y);
		float chips = smoothstep(0.80, 0.82, mix(fine.g, large.g, 0.4) + (0.07 * exp(-metres.y * 4.0)) + 0.06 * marks.r + 0.10 * smoothstep(0.25, 0.0, abs(metres.y - border)) * large.b);
		band *= 1.0 - chips;
		color = mix(color, band_color * (0.92 + 0.16 * large.b), band * 0.96);
		rough = mix(rough, 0.47 + 0.14 * fine.r, band);
		// water stains with a darker edge, dust, soot
		color = mix(color, color * vec3(0.70, 0.60, 0.45), clamp(marks.r, 0.0, 1.0) * 0.8);
		color = mix(color, dirt_color, clamp(marks.a * (0.50 + 1.0 * fine.r), 0.0, 0.8) * 0.62);
		// missing plaster shows the bricks
		hole = smoothstep(0.40, 0.60, marks.g + (fine.g - 0.5) * 0.35 * step(0.01, marks.g));
		vec2 brick_uv = UV / under_size;
		vec3 brick = texture(under_color, brick_uv).rgb * (0.62 + 0.35 * fine.b);
		float rim = smoothstep(0.02, 0.35, marks.g) * (1.0 - hole);
		color = mix(color, vec3(0.56, 0.53, 0.47), rim * 0.55);
		color = mix(color, brick, hole);
		normal = mix(normal, texture(under_normal, brick_uv).rgb, hole);
		rough = mix(rough, 0.92, hole);
		// step from the plaster down to the bricks
		vec2 texel = vec2(0.006) / surface_size;
		float dx = texture(mask, place + vec2(texel.x, 0.0)).g - texture(mask, place - vec2(texel.x, 0.0)).g;
		float dy = texture(mask, place + vec2(0.0, texel.y)).g - texture(mask, place - vec2(0.0, texel.y)).g;
		normal.xy += vec2(dx, -dy) * 0.42;
		occlusion = 1.0 - hole * 0.25;
	}
	float crack = smoothstep(0.10, 0.55, marks.b);
	color = mix(color, vec3(0.045, 0.038, 0.030), crack * 0.85);
	occlusion *= 1.0 - crack * 0.5;

	ALBEDO = color;
	ROUGHNESS = clamp(rough, 0.05, 1.0);
	NORMAL_MAP = normal;
	NORMAL_MAP_DEPTH = normal_strength;
	AO = occlusion;
	SPECULAR = 0.4;
}
