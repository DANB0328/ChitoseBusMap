[out:json][timeout:120][bbox:42.745,141.605,42.925,141.855];
(
way[highway];
way[railway~"^(rail|light_rail)$"];
way[building];
way[landuse~"^(forest|grass|meadow|farmland|orchard|recreation_ground|industrial|residential)$"];
way[leisure~"^(park|garden|pitch)$"];
way[natural~"^(water|wood|wetland)$"];
way[waterway~"^(river|stream|canal)$"];
way[aeroway~"^(runway|taxiway|apron|aerodrome)$"];
nwr[railway=station];
nwr[name~"Rapidus|ラピダス|IIM-1|キウス",i];
relation[type=multipolygon][natural=water];
relation[type=multipolygon][landuse~"forest|farmland"];
);
out body geom;