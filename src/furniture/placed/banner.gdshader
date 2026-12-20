shader_type spatial;
render_mode specular_disabled;
instance uniform float pin_height = 24.0;
instance uniform float wind_cycle = 0.0;

void vertex() {
    // TileDrawing.DrawMultiTileVinesInWind, in logical two-pixel units.
    // Interpolate continuously between tile edges to keep the cloth watertight.
    float d = pin_height - VERTEX.y;
    float t = clamp(d / 24.0, 0.0, 1.0);
    float angle = 0.15 * wind_cycle * t;
    float c = cos(angle);
    float s = sin(angle);
    mat2 turn = mat2(vec2(c, s), vec2(-s, c));
    VERTEX.xy = turn * vec2(VERTEX.x, -d) + vec2(0.0, pin_height + 2.0 * abs(wind_cycle) * t);
    NORMAL.xy = turn * NORMAL.xy;
}

void fragment() {
    ALBEDO = COLOR.rgb;
}
