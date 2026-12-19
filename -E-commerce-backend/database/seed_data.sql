--
-- PostgreSQL database dump
--

\restrict E8vMXnMmff5AvYtJch839iU7UnQqXUK6G68hWtAhmZCZag58P3phQQMDZzQpWUI

-- Dumped from database version 17.6
-- Dumped by pg_dump version 17.6

SET statement_timeout = 0;
SET lock_timeout = 0;
SET idle_in_transaction_session_timeout = 0;
SET transaction_timeout = 0;
SET client_encoding = 'UTF8';
SET standard_conforming_strings = on;
SELECT pg_catalog.set_config('search_path', '', false);
SET check_function_bodies = false;
SET xmloption = content;
SET client_min_messages = warning;
SET row_security = off;

--
-- Data for Name: AspNetRoles; Type: TABLE DATA; Schema: public; Owner: postgres
--

INSERT INTO public."AspNetRoles" VALUES ('d02d0ea1-908e-401f-b0a7-4057d598af6b', 'SuperAdmin', 'SUPERADMIN', 'b30f695a-61c4-456e-9fd4-6025821a9892');


--
-- Data for Name: AspNetRoleClaims; Type: TABLE DATA; Schema: public; Owner: postgres
--



--
-- Data for Name: AspNetUsers; Type: TABLE DATA; Schema: public; Owner: postgres
--

INSERT INTO public."AspNetUsers" VALUES ('57c5a2d3-e778-4dcf-9ad5-df576827e078', 'sara', 'Staff', false, 'nom@email.com', 'NOM@EMAIL.COM', 'nom@email.com', 'NOM@EMAIL.COM', true, 'AQAAAAIAAYagAAAAEBqAj6SVJFd788Pg7RVGIf0BHy6oZ/MnMhkuy+QC/YrNSZdO/43e+zKxopY46zhQZA==', 'JFKJPW2YU5TFAEAZO42HFCZ7UQ76VVHO', '83309c00-b08a-432b-9b3f-637a681c7f86', NULL, false, false, NULL, true, 0);
INSERT INTO public."AspNetUsers" VALUES ('835741e1-be38-433a-970f-282be0e9ad7a', 'sarra benslimen', 'Customer', false, '1:sara1.bs@gmail.com', '1:SARA1.BS@GMAIL.COM', 'sara1.bs@gmail.com', 'SARA1.BS@GMAIL.COM', true, 'AQAAAAIAAYagAAAAEA9xoSOVxLdWsetk3MdcQM3k6RdCjr5VIdxPhyrSC1/5r4O1/lWzvL1gka8DhwFMdA==', '5PHFOIDJO7JJ6N6Y2DLMLCB22RURZGCS', '72f3b478-35c4-4edd-b233-bc4890f88201', NULL, false, false, NULL, true, 0);


--
-- Data for Name: AspNetUserClaims; Type: TABLE DATA; Schema: public; Owner: postgres
--



--
-- Data for Name: AspNetUserLogins; Type: TABLE DATA; Schema: public; Owner: postgres
--



--
-- Data for Name: AspNetUserRoles; Type: TABLE DATA; Schema: public; Owner: postgres
--



--
-- Data for Name: AspNetUserTokens; Type: TABLE DATA; Schema: public; Owner: postgres
--



--
-- Data for Name: Stores; Type: TABLE DATA; Schema: public; Owner: postgres
--

INSERT INTO public."Stores" VALUES (1, 'sara fashion', 'fashion1sara', NULL, NULL, NULL, NULL, NULL, 'nom@email.com', 'TND', 'fr', 'Africa/Tunis', 'Active', '2026-12-17 19:00:51.006947+01', NULL, '2026-12-17 19:00:51.006947+01', NULL);


--
-- Data for Name: AuditLogs; Type: TABLE DATA; Schema: public; Owner: postgres
--

INSERT INTO public."AuditLogs" VALUES (1, NULL, NULL, 'n***@email.com', 'Registration.Started', 'PendingRegistration', 'a73011fa-a031-4abe-b885-1b7329be3866', NULL, NULL, '::1', '2026-12-17 18:57:53.20898+01');
INSERT INTO public."AuditLogs" VALUES (2, NULL, NULL, 'n***@email.com', 'Registration.VerificationFailed', 'PendingRegistration', 'a73011fa-a031-4abe-b885-1b7329be3866', NULL, '{"result": "WrongCode"}', '::1', '2026-12-17 18:58:35.995308+01');
INSERT INTO public."AuditLogs" VALUES (3, NULL, NULL, 'n***@email.com', 'Registration.Verified', 'PendingRegistration', 'a73011fa-a031-4abe-b885-1b7329be3866', NULL, NULL, '::1', '2026-12-17 18:59:26.041157+01');
INSERT INTO public."AuditLogs" VALUES (4, 1, '57c5a2d3-e778-4dcf-9ad5-df576827e078', 'nom@email.com', 'Account.Created', 'User', '57c5a2d3-e778-4dcf-9ad5-df576827e078', NULL, NULL, '::1', '2026-12-17 19:00:51.075033+01');
INSERT INTO public."AuditLogs" VALUES (5, 1, '57c5a2d3-e778-4dcf-9ad5-df576827e078', 'nom@email.com', 'Store.Created', 'Store', '1', NULL, '{"Name": "sara fashion", "Subdomain": "fashion1sara", "subscription": "Trial"}', '::1', '2026-12-17 19:00:51.076971+01');
INSERT INTO public."AuditLogs" VALUES (6, 1, '57c5a2d3-e778-4dcf-9ad5-df576827e078', 'nom@email.com', 'StoreMember.Added', 'StoreMember', '57c5a2d3-e778-4dcf-9ad5-df576827e078', NULL, '{"role": "Owner"}', '::1', '2026-12-17 19:00:51.077608+01');
INSERT INTO public."AuditLogs" VALUES (7, 1, '57c5a2d3-e778-4dcf-9ad5-df576827e078', 'nom@email.com', 'Auth.LoginSucceeded', NULL, NULL, NULL, NULL, '::1', '2026-12-17 19:02:38.126919+01');
INSERT INTO public."AuditLogs" VALUES (8, NULL, '57c5a2d3-e778-4dcf-9ad5-df576827e078', 'n***@email.com', 'Password.ResetRequested', NULL, NULL, NULL, '{"channel": "Email", "accountFound": true}', '::1', '2026-12-17 19:07:40.072998+01');
INSERT INTO public."AuditLogs" VALUES (9, NULL, '57c5a2d3-e778-4dcf-9ad5-df576827e078', NULL, 'Password.ResetCompleted', NULL, NULL, NULL, '{"method": "link"}', '::1', '2026-12-17 19:11:38.256036+01');
INSERT INTO public."AuditLogs" VALUES (10, 1, '57c5a2d3-e778-4dcf-9ad5-df576827e078', 'nom@email.com', 'Auth.LoginSucceeded', NULL, NULL, NULL, NULL, '::1', '2026-12-17 19:11:54.29047+01');
INSERT INTO public."AuditLogs" VALUES (11, NULL, NULL, NULL, 'Auth.LoginFailed', NULL, NULL, NULL, '{"reason": "invalid-identifier"}', '::1', '2026-12-17 22:26:27.233392+01');
INSERT INTO public."AuditLogs" VALUES (12, NULL, NULL, NULL, 'Auth.LoginFailed', NULL, NULL, NULL, '{"reason": "invalid-identifier"}', '::1', '2026-12-17 22:26:28.89672+01');
INSERT INTO public."AuditLogs" VALUES (13, 1, '57c5a2d3-e778-4dcf-9ad5-df576827e078', 'nom@email.com', 'Auth.LoginSucceeded', NULL, NULL, NULL, NULL, '::1', '2026-12-17 22:26:40.680386+01');
INSERT INTO public."AuditLogs" VALUES (14, 1, '57c5a2d3-e778-4dcf-9ad5-df576827e078', 'nom@email.com', 'Auth.LoginSucceeded', NULL, NULL, NULL, NULL, '::1', '2026-12-18 01:12:58.866124+01');
INSERT INTO public."AuditLogs" VALUES (15, 1, '57c5a2d3-e778-4dcf-9ad5-df576827e078', 'nom@email.com', 'Auth.LoginSucceeded', NULL, NULL, NULL, NULL, '::1', '2026-12-18 01:32:27.895845+01');
INSERT INTO public."AuditLogs" VALUES (16, 1, '57c5a2d3-e778-4dcf-9ad5-df576827e078', 'nom@email.com', 'Auth.LoginSucceeded', NULL, NULL, NULL, NULL, '::1', '2026-12-18 02:46:19.938516+01');
INSERT INTO public."AuditLogs" VALUES (17, 1, '57c5a2d3-e778-4dcf-9ad5-df576827e078', 'nom@email.com', 'Auth.LoginSucceeded', NULL, NULL, NULL, NULL, '::1', '2026-12-18 18:12:57.160944+01');
INSERT INTO public."AuditLogs" VALUES (18, 1, NULL, 's***@gmail.com', 'Auth.LoginFailed', NULL, NULL, NULL, '{"reason": "unknown-account", "customer": true}', '::1', '2026-12-18 18:22:49.009471+01');
INSERT INTO public."AuditLogs" VALUES (19, 1, NULL, 's***@gmail.com', 'Registration.Started', 'CustomerRegistration', '5818f84e-858a-433e-80cb-e598ef06f268', NULL, NULL, '::1', '2026-12-18 18:23:47.402685+01');
INSERT INTO public."AuditLogs" VALUES (20, 1, '835741e1-be38-433a-970f-282be0e9ad7a', 's***@gmail.com', 'Account.Created', 'Customer', '835741e1-be38-433a-970f-282be0e9ad7a', NULL, NULL, '::1', '2026-12-18 18:24:03.871461+01');
INSERT INTO public."AuditLogs" VALUES (21, 1, '835741e1-be38-433a-970f-282be0e9ad7a', 's***@gmail.com', 'Auth.LoginSucceeded', NULL, NULL, NULL, NULL, '::1', '2026-12-18 19:02:00.195473+01');
INSERT INTO public."AuditLogs" VALUES (22, 1, '57c5a2d3-e778-4dcf-9ad5-df576827e078', 'nom@email.com', 'Auth.LoginSucceeded', NULL, NULL, NULL, NULL, '::1', '2026-12-18 20:16:21.000415+01');
INSERT INTO public."AuditLogs" VALUES (23, 1, '57c5a2d3-e778-4dcf-9ad5-df576827e078', 'nom@email.com', 'Auth.LoginSucceeded', NULL, NULL, NULL, NULL, '::1', '2026-12-18 21:52:11.86454+01');


--
-- Data for Name: Customers; Type: TABLE DATA; Schema: public; Owner: postgres
--

INSERT INTO public."Customers" VALUES (1, '835741e1-be38-433a-970f-282be0e9ad7a', 'sarra benslimen', 'sara1.bs@gmail.com', NULL, false, NULL, NULL, '2026-12-18 18:24:03.87888+01', NULL, '2026-12-18 18:24:03.87888+01', NULL, 1);


--
-- Data for Name: Carts; Type: TABLE DATA; Schema: public; Owner: postgres
--

INSERT INTO public."Carts" VALUES (1, 1, '2026-12-18 18:24:04.184209+01', '835741e1-be38-433a-970f-282be0e9ad7a', '2026-12-18 18:24:04.184209+01', '835741e1-be38-433a-970f-282be0e9ad7a', 1);


--
-- Data for Name: Categories; Type: TABLE DATA; Schema: public; Owner: postgres
--

INSERT INTO public."Categories" VALUES (2, 'dress', 1, '2026-12-17 22:24:56.54538+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-17 22:24:56.54538+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Categories" VALUES (3, 'Homme', NULL, '2026-12-17 22:52:32.363541+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-17 22:52:32.363541+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Categories" VALUES (4, 'shoes', 3, '2026-12-17 22:52:45.43693+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-17 22:52:45.43693+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Categories" VALUES (5, 'Accessoires', NULL, '2026-12-17 23:08:22.446913+01', NULL, '2026-12-17 23:08:22.446913+01', NULL, 1);
INSERT INTO public."Categories" VALUES (7, 'Sport', NULL, '2026-12-17 23:08:22.446913+01', NULL, '2026-12-17 23:08:22.446913+01', NULL, 1);
INSERT INTO public."Categories" VALUES (8, 'Maison', NULL, '2026-12-17 23:08:22.446913+01', NULL, '2026-12-17 23:08:22.446913+01', NULL, 1);
INSERT INTO public."Categories" VALUES (9, 'Sacs', NULL, '2026-12-17 23:08:22.446913+01', NULL, '2026-12-17 23:08:22.446913+01', NULL, 1);
INSERT INTO public."Categories" VALUES (10, 'Bijoux', NULL, '2026-12-17 23:08:22.446913+01', NULL, '2026-12-17 23:08:22.446913+01', NULL, 1);
INSERT INTO public."Categories" VALUES (11, 'Jupes', 1, '2026-12-17 23:08:22.446913+01', NULL, '2026-12-17 23:08:22.446913+01', NULL, 1);
INSERT INTO public."Categories" VALUES (12, 'Chemises Femme', 1, '2026-12-17 23:08:22.446913+01', NULL, '2026-12-17 23:08:22.446913+01', NULL, 1);
INSERT INTO public."Categories" VALUES (13, 'Baskets', 3, '2026-12-17 23:08:22.446913+01', NULL, '2026-12-17 23:08:22.446913+01', NULL, 1);
INSERT INTO public."Categories" VALUES (14, 'Vestes Homme', 3, '2026-12-17 23:08:22.446913+01', NULL, '2026-12-17 23:08:22.446913+01', NULL, 1);
INSERT INTO public."Categories" VALUES (15, 'Lunettes', 5, '2026-12-17 23:08:22.446913+01', NULL, '2026-12-17 23:08:22.446913+01', NULL, 1);
INSERT INTO public."Categories" VALUES (16, 'Montres', 5, '2026-12-17 23:08:22.446913+01', NULL, '2026-12-17 23:08:22.446913+01', NULL, 1);
INSERT INTO public."Categories" VALUES (17, 'Maquillage', 6, '2026-12-17 23:08:22.446913+01', NULL, '2026-12-17 23:08:22.446913+01', NULL, 1);
INSERT INTO public."Categories" VALUES (18, 'Soins Visage', 6, '2026-12-17 23:08:22.446913+01', NULL, '2026-12-17 23:08:22.446913+01', NULL, 1);
INSERT INTO public."Categories" VALUES (19, 'Tenues Sport', 7, '2026-12-17 23:08:22.446913+01', NULL, '2026-12-17 23:08:22.446913+01', NULL, 1);
INSERT INTO public."Categories" VALUES (22, 'Linge de Maison', 8, '2026-12-17 23:08:22.446913+01', NULL, '2026-12-17 23:08:22.446913+01', NULL, 1);
INSERT INTO public."Categories" VALUES (20, 'équipements Sport', 7, '2026-12-17 23:08:22.446913+01', NULL, '2026-12-17 23:31:23.054329+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Categories" VALUES (21, 'Décoration', 8, '2026-12-17 23:08:22.446913+01', NULL, '2026-12-17 23:31:31.574009+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Categories" VALUES (6, 'Beauté', NULL, '2026-12-17 23:08:22.446913+01', NULL, '2026-12-18 00:39:14.453154+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Categories" VALUES (23, 'Phone Cases', 5, '2026-12-18 20:53:41.021976+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 20:53:41.021976+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Categories" VALUES (25, 'Bébé & Enfant', NULL, '2026-12-18 22:21:17.623555+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 22:21:17.623555+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Categories" VALUES (26, 'Électroménager', NULL, '2026-12-18 22:21:44.19985+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 22:21:44.19985+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Categories" VALUES (1, 'Femme', NULL, '2026-12-17 22:24:41.023933+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 22:24:51.788616+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Categories" VALUES (24, 'Électronique', NULL, '2026-12-18 22:14:47.386074+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 22:25:10.498599+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);


--
-- Data for Name: Products; Type: TABLE DATA; Schema: public; Owner: postgres
--

INSERT INTO public."Products" VALUES (10, 'Patek Philippe watch', 'T11', 'A legendary vintage Patek with perpetual calendar, chronograph and moon phase.', 'One of the most famous collector watches ever made. It has a yellow-gold case, a silvered dial with day and month windows, a date and moon-phase sub-dial at 6, and two chronograph sub-dials. The dial is co-signed "HOWES" (the retailer). It is on a brown grained leather strap. The real watch is a museum and auction piece.', 140.000, 120.000, NULL, 0, 5, 'Active', NULL, '2026-12-18 00:28:36.726264+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:28:36.726264+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Products" VALUES (1, 'Shoe pointu', 'T145', 'you gain aura points once you wear it.', '#classy #elegant', 80.000, 70.000, 50.000, 12, 5, 'Inactive', 4, '2026-12-17 22:48:35.233204+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-17 22:53:09.476695+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Products" VALUES (4, 'Chemise Classique', 'FEM-003', 'Chemise fÃ©minine Ã©lÃ©gante', 'Chemise parfaite pour un style quotidien.', 85.000, NULL, 40.000, 18, 5, 'Active', 12, '2026-12-17 23:08:22.446913+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-17 23:08:22.446913+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Products" VALUES (5, 'Baskets Urban', 'HOM-001', 'Baskets modernes pour homme', 'Chaussures confortables pour usage quotidien.', 150.000, 129.000, 80.000, 10, 3, 'Active', 13, '2026-12-17 23:08:22.446913+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-17 23:08:22.446913+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Products" VALUES (11, 'LIGE moon phase watch', 'T44', 'Rose-gold chronograph look with a moon phase, on brown leather.', 'A rose-gold-tone case with a textured white dial, Roman numerals, a moon-phase window at 12, and chronograph-style sub-dials. It comes on a brown croc-embossed leather strap. It''s an affordable fashion watch with a luxury dress-watch loo', 150.000, NULL, NULL, 44, 5, 'Active', 16, '2026-12-18 00:33:08.172825+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:33:08.172825+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Products" VALUES (12, 'geaoge RR martin watch by Blancpain', 'T45', 'A haute-horlogerie Blancpain with an open dial and a carrousel.', 'A red-gold case with a white enamel-style ring with Roman numerals. The open centre shows the skeletonised movement and the carrousel (a rotating cage, similar to a tourbillon) at 6 o''clock. The watch also has a minute repeater and a flyback chronograph. It is on a brown alligator strap and is one of Blancpain''s most complicated pieces.', 170.000, NULL, NULL, 7, 5, 'Active', 16, '2026-12-18 00:34:30.953109+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:35:17.983495+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Products" VALUES (6, 'phone case arctic', 'HOM-002', 'arctic monkeys', NULL, 180.000, NULL, 95.000, 8, 3, 'Active', 23, '2026-12-17 23:08:22.446913+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 21:04:43.916226+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Products" VALUES (2, 'Robe chick', 'FEM-001', 'Robe chic pour occasions spÃ©ciales', 'Robe Ã©lÃ©gante avec finition raffinÃ©e.', 120.000, 99.000, 65.000, 15, 5, 'Active', 2, '2026-12-17 23:08:22.446913+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-17 23:30:59.860073+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Products" VALUES (13, 'Seiko Presage watch', 'T46', 'Japanese automatic GMT with a sharp, faceted case.', 'An angular steel case with a 24-hour GMT bezel and a cream dial with a hemp-leaf texture. It has rose-gold hands and markers, a power-reserve indicator and a date sub-dial. It runs on Seiko''s automatic movement and comes on a steel bracelet.', 111.000, NULL, NULL, 5, 5, 'Inactive', 16, '2026-12-18 00:36:42.157547+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:36:42.157547+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Products" VALUES (9, 'Page 3 – Casio MTP-V300D-1A (black dial)', 'T1', 'Casio multi-dial steel watch with a bold black face.', 'A Casio Standard watch with a polished steel case and bracelet. The black dial has three sub-dials for day, date and 24-hour time. It''s a quartz watch, water resistant, and has a sporty-elegant look for a low price.', 120.000, NULL, NULL, 13, 2, 'Active', 16, '2026-12-18 00:05:24.503718+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:26:42.898706+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Products" VALUES (8, 'Montre argente', 'ACC-002', 'British-brand dress-sport watch with a silver dial and date.', 'A Rotary watch with a brushed and polished steel case, a silver sunray dial, luminous baton markers and hands, and a date window. The "EST 1895" text is on the minute track. It comes on a matching 3-link steel bracelet and is a reliable everyday watch with a classic look.', 210.000, 189.000, 120.000, 7, 8, 'Active', 16, '2026-12-17 23:08:22.446913+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:27:14.138351+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Products" VALUES (14, 'Fossil Neutra  FS5380 watch', 'T50', 'Minimalist chronograph with a cream dial and brown leather strap.', ': A steel case with a cream dial, Roman numerals at 12 and 6, three chronograph sub-dials and a date window. It''s on a tan-brown leather strap and is a popular casual-smart watch for gifting.', 1222.000, NULL, NULL, 78, 5, 'Active', 16, '2026-12-18 00:40:39.910384+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:41:16.224728+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Products" VALUES (15, 'Casio LTP', 'T60', 'Small, classic gold Casio for everyday wear.', 'A petite gold-tone case with a white sunray dial, slim gold markers and quartz movement. It''s on a black leather strap and has a simple, timeless style.', 170.000, NULL, NULL, 14, 5, 'Active', 16, '2026-12-18 00:43:03.778525+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:43:03.778525+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Products" VALUES (18, 'CILOA vintage watch', 'T90', 'Roman-numeral bracelet watch', ', decorative lugs and champagne Roman-numeral dial as page 16, but on a light beige leather strap. It''s a softer, lighter colourway.', 170.000, NULL, NULL, 37, 5, 'Active', 16, '2026-12-18 00:59:51.686343+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:59:51.686343+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Products" VALUES (17, 'women ''s watch', 'T80', 'All-brown bracelet watch with a brown dial.
and 
Minimal rose-bronze watch with no markers.', 'A slim round case and link bracelet, both in a coffee-brown finish. The brown dial has silver hands and Roman numerals. It''s a modern, monochrome look that''s easy to match with autumn outfits.

and other varaint ,thin bronze-rose-tone case and bracelet with a clean brown sunray dial and no numerals. It''s elegant, light and understated.', 210.000, NULL, NULL, 7, 5, 'Active', 16, '2026-12-18 00:53:26.03153+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:54:59.386323+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Products" VALUES (19, 'Wuliu browline round glasses', 'T100', 'Retro half-rim round frames in brown and gold.', 'A browline (clubmaster-style) frame with a brown acetate top bar and stud details, thin gold metal rims and bridge, adjustable nose pads, and brown temples with gold tips. It works as a vintage-intellectual style for prescription or blue-light lenses.', 75.000, NULL, NULL, 4, 5, 'Active', 15, '2026-12-18 01:02:50.199382+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 01:02:50.199382+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Products" VALUES (7, 'Lunettes Soleil', 'ACC-001', 'Lunettes de soleil tendance', 'Accessoire moderne pour compléter votre look.', 65.000, 55.000, 25.000, 39, 5, 'Active', 15, '2026-12-17 23:08:22.446913+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 21:13:05.932794+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Products" VALUES (3, 'iphone case blue', 'FEM-002', 'blue phone case', NULL, 75.000, 65.000, 35.000, 30, 21, 'Active', 23, '2026-12-17 23:08:22.446913+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 21:15:07.408948+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Products" VALUES (16, 'IEKE oval watch', 'T70', 'Oval vintage-style ladies'' watch in wine red.', 'A small oval gold-tone case with a glossy burgundy sunray dial, slim gold markers and a crystal at 12. It''s on a matching burgundy pebbled leather strap and is a trendy, feminine piece.', 111.000, NULL, NULL, 33, 5, 'Inactive', 16, '2026-12-18 00:46:28.952184+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 01:03:54.327145+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Products" VALUES (20, 'Game of Thrones: Westeros Map Galaxy Cases', 'T110', NULL, 'Unleash your inner Game of Thrones fan with the intricately detailed Westeros Map design on our Galaxy Cases. The legendary map of the Seven Kingdoms is beautifully rendered on high-quality materials, ensuring a durable and stylish case for your device.', 50.000, 46.000, NULL, 7, 2, 'Active', 23, '2026-12-18 20:56:39.116442+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 20:57:22.96882+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Products" VALUES (21, 'iphone use case', 'T120', NULL, 'attack on titan or taylor swift or arctict monkeys', 60.000, NULL, NULL, 8, 5, 'Active', 23, '2026-12-18 20:59:15.290817+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 20:59:15.290817+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Products" VALUES (22, 'iphone case', 'T122', 'taylor swift', NULL, 60.000, NULL, NULL, 7, 5, 'Active', 23, '2026-12-18 21:01:23.575003+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 21:01:23.575003+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."Products" VALUES (23, 'phone case', 'T123', NULL, NULL, 45.000, NULL, NULL, 4, 5, 'Active', 23, '2026-12-18 21:02:59.613592+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 21:02:59.613592+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);


--
-- Data for Name: ProductVariants; Type: TABLE DATA; Schema: public; Owner: postgres
--

INSERT INTO public."ProductVariants" VALUES (1, 9, 'M', 'bleu', NULL, 'T2', 125.000, 8, '2026-12-18 00:22:31.345404+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:22:31.345404+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductVariants" VALUES (2, 9, NULL, 'noir', NULL, 'T3', 120.000, 5, '2026-12-18 00:23:15.408046+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:23:15.408046+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductVariants" VALUES (3, 13, 'M', 'beige', NULL, 'T47', NULL, 5, '2026-12-18 00:38:24.60734+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:38:24.60734+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductVariants" VALUES (4, 15, 'M', 'gold, white dial, black leather', NULL, 'T61', NULL, 7, '2026-12-18 00:43:48.034391+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:43:48.034391+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductVariants" VALUES (5, 15, 'L', 'gold, cream dial, brown leather', NULL, 'T62', NULL, 7, '2026-12-18 00:44:23.741801+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:44:23.741801+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductVariants" VALUES (6, 16, NULL, 'burgandy', NULL, 'T71', NULL, 8, '2026-12-18 00:47:37.401704+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:47:37.401704+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductVariants" VALUES (7, 16, NULL, 'hampagne dial, brown leather', NULL, 'T72', 130.000, 7, '2026-12-18 00:48:11.107191+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:48:11.107191+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductVariants" VALUES (8, 17, NULL, 'chocolate brown steel', NULL, 'T84', NULL, 0, '2026-12-18 00:54:01.011015+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:54:01.011015+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductVariants" VALUES (9, 17, NULL, 'rose gold', NULL, 'T81', 255.000, 7, '2026-12-18 00:54:44.508289+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:54:44.508289+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductVariants" VALUES (11, 18, NULL, 'brown leather strap', NULL, 'T91', NULL, 15, '2026-12-18 01:00:08.240821+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 01:00:08.240821+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductVariants" VALUES (12, 18, NULL, 'brown steel watch', NULL, 'T92', NULL, 4, '2026-12-18 01:01:11.101858+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 01:01:11.101858+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductVariants" VALUES (13, 18, NULL, 'beige leather strap', NULL, 'T93', NULL, 18, '2026-12-18 01:01:32.458191+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 01:01:32.458191+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductVariants" VALUES (10, 16, NULL, 'golden steel', NULL, 'T73', NULL, 18, '2026-12-18 00:56:33.847487+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:56:33.847487+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductVariants" VALUES (14, 21, NULL, 'blanc', NULL, 'T121', NULL, 8, '2026-12-18 21:00:06.238696+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 21:00:06.238696+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductVariants" VALUES (15, 7, NULL, 'black', NULL, 'L1', NULL, 25, '2026-12-18 21:09:22.860405+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 21:09:22.860405+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductVariants" VALUES (16, 7, NULL, 'rouge', NULL, 'L2', NULL, 0, '2026-12-18 21:09:36.614937+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 21:09:36.614937+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductVariants" VALUES (17, 7, NULL, 'maron', NULL, 'L3', NULL, 14, '2026-12-18 21:09:55.947716+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 21:09:55.947716+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);


--
-- Data for Name: CartItems; Type: TABLE DATA; Schema: public; Owner: postgres
--



--
-- Data for Name: CustomerAddresses; Type: TABLE DATA; Schema: public; Owner: postgres
--

INSERT INTO public."CustomerAddresses" VALUES (1, 1, 'bureau', 'sarra benslimen', '+21698384088', 'rue public 5066', 'teboubla', 'Monastir', '5066', true, '2026-12-18 19:29:14.714639+01', '835741e1-be38-433a-970f-282be0e9ad7a', '2026-12-18 19:29:14.714639+01', '835741e1-be38-433a-970f-282be0e9ad7a', 1);


--
-- Data for Name: CustomerRegistrations; Type: TABLE DATA; Schema: public; Owner: postgres
--

INSERT INTO public."CustomerRegistrations" VALUES (1, '5818f84e-858a-433e-80cb-e598ef06f268', 'sarra benslimen', 'Email', 'sara1.bs@gmail.com', NULL, '', NULL, NULL, '2026-12-18 18:23:47.260639+01', 1, 0, '2026-12-18 18:23:47.260639+01', '2026-12-19 18:23:47.260639+01', '2026-12-18 18:24:03.737596+01', '2026-12-18 18:23:47.421255+01', NULL, '2026-12-18 18:24:03.878887+01', NULL, 1);


--
-- Data for Name: DeliveryMethods; Type: TABLE DATA; Schema: public; Owner: postgres
--

INSERT INTO public."DeliveryMethods" VALUES (1, 'livraison domicile 1', NULL, 8.000, true, 0, '2026-12-18 20:09:32.129997+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 20:17:00.686464+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1, 'Mon propre service de livraison', NULL, '{Ariana,"Ben Arous","La Manouba",Tunis}', NULL, NULL, 'HomeDelivery');
INSERT INTO public."DeliveryMethods" VALUES (2, 'liv domicile 2', NULL, 8.000, true, 1, '2026-12-18 20:17:59.35338+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 20:17:59.35338+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1, 'Aramex', 200.000, '{Ariana,Béja,"Ben Arous",Bizerte,Gabès,Gafsa,Jendouba,Kairouan,Kasserine,Kébili,"Le Kef",Mahdia,"La Manouba",Médenine,Monastir,Nabeul,Sfax,"Sidi Bouzid",Siliana,Sousse,Tataouine,Tozeur,Tunis,Zaghouan}', 4, 2, 'HomeDelivery');
INSERT INTO public."DeliveryMethods" VALUES (3, 'express', 'Speed: Often same-day, next-day, or a few business days depending on the carrier, route, and customs clearance.', 9.000, true, 2, '2026-12-18 20:20:26.780496+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 20:20:26.780496+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1, 'Mon propre service de livraison', 150.000, '{Ariana,"Ben Arous",Mahdia,"La Manouba",Monastir,Sousse,Tunis}', 2, 1, 'Express');


--
-- Data for Name: Orders; Type: TABLE DATA; Schema: public; Owner: postgres
--

INSERT INTO public."Orders" VALUES (1, 1001, 1, 'de50862c-33fa-4d31-ae77-21659924c3b7', 'Pending', 'CashOnDelivery', 'sarra benslimen', 'sara1.bs@gmail.com', NULL, 'sarra benslimen', '+21698384088', 'rue public 5066', 'teboubla', 'Monastir', '5066', 'liv domicile 2', '2 à 4 jours', 720.000, 0.000, 0.000, 720.000, NULL, '2026-12-18 20:24:22.843918+01', '2026-12-18 20:24:23.088474+01', '835741e1-be38-433a-970f-282be0e9ad7a', '2026-12-18 20:24:23.088474+01', '835741e1-be38-433a-970f-282be0e9ad7a', 1);
INSERT INTO public."Orders" VALUES (2, 1002, 1, '76a4c8c6-4ab2-499c-a47f-e58d61158b71', 'Pending', 'CashOnDelivery', 'sarra benslimen', 'sara1.bs@gmail.com', NULL, 'sarra benslimen', '+21698384088', 'rue public 5066', 'teboubla', 'Monastir', '5066', 'liv domicile 2', '2 à 4 jours', 105.000, 0.000, 8.000, 113.000, NULL, '2026-12-18 21:19:09.959335+01', '2026-12-18 21:19:09.962411+01', '835741e1-be38-433a-970f-282be0e9ad7a', '2026-12-18 21:19:09.962411+01', '835741e1-be38-433a-970f-282be0e9ad7a', 1);


--
-- Data for Name: OrderItems; Type: TABLE DATA; Schema: public; Owner: postgres
--

INSERT INTO public."OrderItems" VALUES (1, 1, 19, NULL, 'Wuliu browline round glasses', NULL, 'T100', 75.000, 4, 300.000, '2026-12-18 20:24:23.088516+01', '835741e1-be38-433a-970f-282be0e9ad7a', '2026-12-18 20:24:23.088516+01', '835741e1-be38-433a-970f-282be0e9ad7a', 1);
INSERT INTO public."OrderItems" VALUES (2, 1, 9, 1, 'Page 3 – Casio MTP-V300D-1A (black dial)', 'M / bleu', 'T2', 125.000, 2, 250.000, '2026-12-18 20:24:23.088517+01', '835741e1-be38-433a-970f-282be0e9ad7a', '2026-12-18 20:24:23.088517+01', '835741e1-be38-433a-970f-282be0e9ad7a', 1);
INSERT INTO public."OrderItems" VALUES (3, 1, 15, 5, 'Casio LTP', 'L / gold, cream dial, brown leather', 'T62', 170.000, 1, 170.000, '2026-12-18 20:24:23.088518+01', '835741e1-be38-433a-970f-282be0e9ad7a', '2026-12-18 20:24:23.088518+01', '835741e1-be38-433a-970f-282be0e9ad7a', 1);
INSERT INTO public."OrderItems" VALUES (4, 2, 21, 14, 'iphone use case', 'blanc', 'T121', 60.000, 1, 60.000, '2026-12-18 21:19:09.962418+01', '835741e1-be38-433a-970f-282be0e9ad7a', '2026-12-18 21:19:09.962418+01', '835741e1-be38-433a-970f-282be0e9ad7a', 1);
INSERT INTO public."OrderItems" VALUES (5, 2, 23, NULL, 'phone case', NULL, 'T123', 45.000, 1, 45.000, '2026-12-18 21:19:09.962419+01', '835741e1-be38-433a-970f-282be0e9ad7a', '2026-12-18 21:19:09.962419+01', '835741e1-be38-433a-970f-282be0e9ad7a', 1);


--
-- Data for Name: OrderStatusHistory; Type: TABLE DATA; Schema: public; Owner: postgres
--

INSERT INTO public."OrderStatusHistory" VALUES (1, 1, NULL, 'Pending', '2026-12-18 20:24:22.843918+01', '835741e1-be38-433a-970f-282be0e9ad7a', 'Commande passée par le client.', '2026-12-18 20:24:23.088521+01', '835741e1-be38-433a-970f-282be0e9ad7a', '2026-12-18 20:24:23.088521+01', '835741e1-be38-433a-970f-282be0e9ad7a', 1);
INSERT INTO public."OrderStatusHistory" VALUES (2, 2, NULL, 'Pending', '2026-12-18 21:19:09.959335+01', '835741e1-be38-433a-970f-282be0e9ad7a', 'Commande passée par le client.', '2026-12-18 21:19:09.96242+01', '835741e1-be38-433a-970f-282be0e9ad7a', '2026-12-18 21:19:09.96242+01', '835741e1-be38-433a-970f-282be0e9ad7a', 1);


--
-- Data for Name: PasswordResetCodes; Type: TABLE DATA; Schema: public; Owner: postgres
--



--
-- Data for Name: Payments; Type: TABLE DATA; Schema: public; Owner: postgres
--

INSERT INTO public."Payments" VALUES (1, 1, 'CashOnDelivery', 'Pending', 720.000, NULL, '2026-12-18 20:24:23.088519+01', '835741e1-be38-433a-970f-282be0e9ad7a', '2026-12-18 20:24:23.088519+01', '835741e1-be38-433a-970f-282be0e9ad7a', 1);
INSERT INTO public."Payments" VALUES (2, 2, 'CashOnDelivery', 'Pending', 113.000, NULL, '2026-12-18 21:19:09.962419+01', '835741e1-be38-433a-970f-282be0e9ad7a', '2026-12-18 21:19:09.962419+01', '835741e1-be38-433a-970f-282be0e9ad7a', 1);


--
-- Data for Name: PendingRegistrations; Type: TABLE DATA; Schema: public; Owner: postgres
--

INSERT INTO public."PendingRegistrations" VALUES (1, 'a73011fa-a031-4abe-b885-1b7329be3866', 'Email', 'nom@email.com', NULL, '', NULL, NULL, '2026-12-17 18:57:52.941339+01', 1, 1, '2026-12-17 18:59:26.02613+01', NULL, NULL, '2026-12-17 18:57:52.941339+01', '2026-12-18 18:57:52.941339+01', '2026-12-17 19:00:50.769695+01');


--
-- Data for Name: Plans; Type: TABLE DATA; Schema: public; Owner: postgres
--

INSERT INTO public."Plans" VALUES (1, 'Starter', 110.000, 1100.000, 100, 2, true, 1, '2026-12-17 04:01:00.418529+01', NULL, '2026-12-17 04:01:00.418529+01', NULL);
INSERT INTO public."Plans" VALUES (2, 'Business', 300.000, 3000.000, 1000, 10, true, 2, '2026-12-17 04:01:00.419298+01', NULL, '2026-12-17 04:01:00.419298+01', NULL);
INSERT INTO public."Plans" VALUES (3, 'Enterprise', 400.000, 4000.000, NULL, NULL, true, 3, '2026-12-17 04:01:00.419299+01', NULL, '2026-12-17 04:01:00.419299+01', NULL);


--
-- Data for Name: ProductImages; Type: TABLE DATA; Schema: public; Owner: postgres
--

INSERT INTO public."ProductImages" VALUES (8, 11, 'stores/1/products/11/0d317aa3cf7743189752e03d2dc13727.png', 'stores/1/products/11/0d317aa3cf7743189752e03d2dc13727_thumb.png', 'image/png', 391, 584, 276383, 'classical men watch.PNG', true, 0, '2026-12-18 00:33:18.477112+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:33:18.477112+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductImages" VALUES (9, 12, 'stores/1/products/12/c21b93ec26b24904b8c5cc7c9ba4f4c3.png', 'stores/1/products/12/c21b93ec26b24904b8c5cc7c9ba4f4c3_thumb.png', 'image/png', 369, 584, 350341, 'george RR martin.PNG', true, 0, '2026-12-18 00:34:43.649276+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:34:43.649276+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductImages" VALUES (10, 13, 'stores/1/products/13/e64086ce14444f91b251b233467eaa2e.png', 'stores/1/products/13/e64086ce14444f91b251b233467eaa2e_thumb.png', 'image/png', 449, 594, 353351, 'seiko watch.PNG', true, 0, '2026-12-18 00:37:26.654727+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:37:26.654727+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductImages" VALUES (11, 14, 'stores/1/products/14/3768447e95824e5d844687a66149a296.png', 'stores/1/products/14/3768447e95824e5d844687a66149a296_thumb.png', 'image/png', 394, 425, 169681, 'watch.PNG', true, 0, '2026-12-18 00:41:02.96902+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:41:02.96902+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductImages" VALUES (1, 9, 'stores/1/products/9/ac6666056be84e6392dbafac47607a3e.png', 'stores/1/products/9/ac6666056be84e6392dbafac47607a3e_thumb.png', 'image/png', 365, 497, 249726, 'casio men watch v2.PNG', false, 1, '2026-12-18 00:07:03.999728+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:24:46.558553+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductImages" VALUES (3, 9, 'stores/1/products/9/8238bdbb5c554be391f10c0d4f56a4e4.png', 'stores/1/products/9/8238bdbb5c554be391f10c0d4f56a4e4_thumb.png', 'image/png', 482, 569, 291781, 'casio men watch.PNG', true, 0, '2026-12-18 00:23:38.808527+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:24:46.55856+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductImages" VALUES (4, 8, 'stores/1/products/8/cb30e1d2a8664657b0271230c0b6c693.png', 'stores/1/products/8/cb30e1d2a8664657b0271230c0b6c693_thumb.png', 'image/png', 546, 708, 180386, '1.PNG', true, 0, '2026-12-18 00:25:34.755614+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:25:34.755614+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductImages" VALUES (5, 8, 'stores/1/products/8/860a20fed0c14d47a3d2fca29bc8c8d9.png', 'stores/1/products/8/860a20fed0c14d47a3d2fca29bc8c8d9_thumb.png', 'image/png', 601, 768, 332264, '2.PNG', false, 1, '2026-12-18 00:25:35.220418+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:25:35.220418+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductImages" VALUES (6, 10, 'stores/1/products/10/719446ac53154383a227e57e9802d827.png', 'stores/1/products/10/719446ac53154383a227e57e9802d827_thumb.png', 'image/png', 561, 585, 542948, 'classical men watch 2 pic.PNG', true, 0, '2026-12-18 00:29:31.971117+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:29:31.971117+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductImages" VALUES (12, 15, 'stores/1/products/15/25675013a3ca4bd5831a71693bc25ba1.png', 'stores/1/products/15/25675013a3ca4bd5831a71693bc25ba1_thumb.png', 'image/png', 497, 588, 216569, 'watch vv 1.PNG', true, 0, '2026-12-18 00:43:18.995132+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:43:18.995132+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductImages" VALUES (13, 15, 'stores/1/products/15/975a03e905f74cec80467787b66674d0.png', 'stores/1/products/15/975a03e905f74cec80467787b66674d0_thumb.png', 'image/png', 339, 558, 147883, 'watch vv2.PNG', false, 1, '2026-12-18 00:43:19.093157+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:43:19.093157+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductImages" VALUES (16, 17, 'stores/1/products/17/cc0f286b7d974b78ae8b502fb0974a6e.png', 'stores/1/products/17/cc0f286b7d974b78ae8b502fb0974a6e_thumb.png', 'image/png', 475, 576, 336866, 'woman watch v1.PNG', true, 0, '2026-12-18 00:53:38.694314+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:53:38.694314+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductImages" VALUES (17, 17, 'stores/1/products/17/1949b82f845641ac951473141c3fe027.png', 'stores/1/products/17/1949b82f845641ac951473141c3fe027_thumb.png', 'image/png', 495, 558, 391836, 'women watch v2.PNG', false, 1, '2026-12-18 00:53:38.929213+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:53:38.929213+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductImages" VALUES (15, 16, 'stores/1/products/16/c251d35629864f288ff6562043e6fe7c.png', 'stores/1/products/16/c251d35629864f288ff6562043e6fe7c_thumb.png', 'image/png', 425, 584, 231880, 'woen watch2.PNG', false, 2, '2026-12-18 00:47:12.095819+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:56:49.471039+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductImages" VALUES (14, 16, 'stores/1/products/16/9539e0e7627140088520d8a025d04bfb.png', 'stores/1/products/16/9539e0e7627140088520d8a025d04bfb_thumb.png', 'image/png', 420, 587, 270874, 'woen watch 2 v2.PNG', false, 1, '2026-12-18 00:47:11.985917+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:56:50.998693+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductImages" VALUES (18, 16, 'stores/1/products/16/81cb615c18fc4e4581b4682e0e07b9f7.png', 'stores/1/products/16/81cb615c18fc4e4581b4682e0e07b9f7_thumb.png', 'image/png', 488, 444, 291712, 'woen watch v3.PNG', true, 0, '2026-12-18 00:56:43.09553+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:56:50.998696+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductImages" VALUES (20, 18, 'stores/1/products/18/2f3074582cd6441e8a2bd77291b39a2a.png', 'stores/1/products/18/2f3074582cd6441e8a2bd77291b39a2a_thumb.png', 'image/png', 428, 614, 344497, 'woman watch 4.PNG', false, 2, '2026-12-18 01:01:43.00925+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 01:01:48.379016+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductImages" VALUES (24, 21, 'stores/1/products/21/d76ff5fca76040d881427686a9bf7f9f.png', 'stores/1/products/21/d76ff5fca76040d881427686a9bf7f9f_thumb.png', 'image/png', 494, 568, 360498, 'attack on titan phone case.PNG', true, 0, '2026-12-18 20:59:41.052727+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 20:59:41.052727+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductImages" VALUES (19, 18, 'stores/1/products/18/57dadb23dffa40e882bfb7336bea63e8.png', 'stores/1/products/18/57dadb23dffa40e882bfb7336bea63e8_thumb.png', 'image/png', 481, 582, 364651, 'women watch.PNG', false, 1, '2026-12-18 01:01:42.811952+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 01:01:50.038982+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductImages" VALUES (21, 18, 'stores/1/products/18/4fb5dfb777dd4572b241c8b1e436912f.png', 'stores/1/products/18/4fb5dfb777dd4572b241c8b1e436912f_thumb.png', 'image/png', 509, 596, 370734, 'women watch 3.PNG', true, 0, '2026-12-18 01:01:43.184435+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 01:01:50.038986+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductImages" VALUES (22, 19, 'stores/1/products/19/fbdc8f238f7642bd87273984102d66c8.png', 'stores/1/products/19/fbdc8f238f7642bd87273984102d66c8_thumb.png', 'image/png', 489, 589, 398026, 'glasses.PNG', true, 0, '2026-12-18 01:03:02.549763+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 01:03:02.549763+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductImages" VALUES (23, 20, 'stores/1/products/20/55ec9aed90c7467d9735b165498aa8d3.png', 'stores/1/products/20/55ec9aed90c7467d9735b165498aa8d3_thumb.png', 'image/png', 412, 686, 301498, 'game of throne.PNG', true, 0, '2026-12-18 20:57:09.793209+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 20:57:09.793209+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductImages" VALUES (26, 22, 'stores/1/products/22/5528404f6dc04228a4a01c0d2cdae740.png', 'stores/1/products/22/5528404f6dc04228a4a01c0d2cdae740_thumb.png', 'image/png', 429, 600, 406874, 'talor swift 1.PNG', true, 0, '2026-12-18 21:02:06.737271+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 21:02:06.737271+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductImages" VALUES (27, 23, 'stores/1/products/23/03f74811a36f40ebba060b5dc2bb43a2.png', 'stores/1/products/23/03f74811a36f40ebba060b5dc2bb43a2_thumb.png', 'image/png', 484, 586, 313315, 'phone case blck.PNG', true, 0, '2026-12-18 21:03:08.649309+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 21:03:08.649309+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductImages" VALUES (28, 6, 'stores/1/products/6/b9a9e65badfa4a5e946faf3460560dc6.png', 'stores/1/products/6/b9a9e65badfa4a5e946faf3460560dc6_thumb.png', 'image/png', 369, 639, 411260, '1 arctic monkeys.PNG', true, 0, '2026-12-18 21:04:16.543093+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 21:04:16.543093+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductImages" VALUES (29, 5, 'stores/1/products/5/1925592cd03c41b68d111d760b4fa1b9.png', 'stores/1/products/5/1925592cd03c41b68d111d760b4fa1b9_thumb.png', 'image/png', 469, 656, 451383, 'swan phone case.PNG', true, 0, '2026-12-18 21:05:26.906948+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 21:05:26.906948+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductImages" VALUES (30, 4, 'stores/1/products/4/9495d9441eb4471089254c951fbd0e7d.png', 'stores/1/products/4/9495d9441eb4471089254c951fbd0e7d_thumb.png', 'image/png', 414, 603, 263380, 'spider phone case.PNG', true, 0, '2026-12-18 21:06:16.381995+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 21:06:16.381995+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductImages" VALUES (31, 7, 'stores/1/products/7/170210c8f71140aeb5f133e367afddd6.png', 'stores/1/products/7/170210c8f71140aeb5f133e367afddd6_thumb.png', 'image/png', 664, 481, 212877, 'lunette soleil 1.PNG', true, 0, '2026-12-18 21:08:56.611395+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 21:08:56.611395+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductImages" VALUES (32, 7, 'stores/1/products/7/3d7a50c33828434d9bc1c046a9c3ba3d.png', 'stores/1/products/7/3d7a50c33828434d9bc1c046a9c3ba3d_thumb.png', 'image/png', 670, 433, 232511, 'lunette soleil v2.PNG', false, 1, '2026-12-18 21:08:56.779311+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 21:08:56.779311+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductImages" VALUES (33, 7, 'stores/1/products/7/11917e2b3ebd4234b826b30af46b4637.png', 'stores/1/products/7/11917e2b3ebd4234b826b30af46b4637_thumb.png', 'image/png', 678, 517, 245485, 'soleil.PNG', false, 2, '2026-12-18 21:13:01.539591+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 21:13:01.539591+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductImages" VALUES (34, 3, 'stores/1/products/3/d2cdcb7e339a4c9e9af0ce238978d378.png', 'stores/1/products/3/d2cdcb7e339a4c9e9af0ce238978d378_thumb.png', 'image/png', 459, 588, 307668, 'phone case blue.PNG', true, 0, '2026-12-18 21:14:28.987814+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 21:14:28.987814+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."ProductImages" VALUES (35, 2, 'stores/1/products/2/ba498d865028462dbd59533b4a6f5cce.png', 'stores/1/products/2/ba498d865028462dbd59533b4a6f5cce_thumb.png', 'image/png', 403, 605, 519344, 'phone case 2.PNG', true, 0, '2026-12-18 21:15:57.343497+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 21:15:57.343497+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);


--
-- Data for Name: RefreshTokens; Type: TABLE DATA; Schema: public; Owner: postgres
--

INSERT INTO public."RefreshTokens" VALUES (1, '57c5a2d3-e778-4dcf-9ad5-df576827e078', 'C3AEA4803210D9F8D11438A4C39E66A4238B344927B96B7323BD3AD6B8AA8E5C', 1, '2026-12-17 19:00:51.315533+01', '2026-12-31 19:00:51.315533+01', '::1', '2026-12-17 19:01:07.915613+01', NULL, 'logout');
INSERT INTO public."RefreshTokens" VALUES (2, '57c5a2d3-e778-4dcf-9ad5-df576827e078', '3C83E46A19095593FB4771330BB109C184DEA152806F0422148AB4643210B6CA', 1, '2026-12-17 19:02:38.123347+01', '2026-12-31 19:02:38.123347+01', '::1', '2026-12-17 19:02:45.432969+01', NULL, 'logout');
INSERT INTO public."RefreshTokens" VALUES (3, '57c5a2d3-e778-4dcf-9ad5-df576827e078', 'B4F09C276B96CA78327AD192EF18172D901427D630E438D475EDCB291F0403C8', 1, '2026-12-17 19:11:54.279449+01', '2026-12-31 19:11:54.279449+01', '::1', '2026-12-17 22:23:47.34659+01', '550274AF4749FD398545110A81FD68DE086E54315CCBE6FBC8F29F3080EEE2E1', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (4, '57c5a2d3-e778-4dcf-9ad5-df576827e078', '550274AF4749FD398545110A81FD68DE086E54315CCBE6FBC8F29F3080EEE2E1', 1, '2026-12-17 22:23:47.456216+01', '2026-12-31 22:23:47.456216+01', '::1', '2026-12-17 22:26:24.280511+01', NULL, 'logout');
INSERT INTO public."RefreshTokens" VALUES (5, '57c5a2d3-e778-4dcf-9ad5-df576827e078', 'E842F6DB8E598E806F9423F3F8E146ED881334B140B4C9A731A14BE750AE76C7', 1, '2026-12-17 22:26:40.67818+01', '2026-12-31 22:26:40.67818+01', '::1', '2026-12-17 22:34:21.319524+01', 'EBDA4D573B55E413D8C2A4620491D865EF9A68A76658656F2A362A6B63AAD8B9', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (6, '57c5a2d3-e778-4dcf-9ad5-df576827e078', 'EBDA4D573B55E413D8C2A4620491D865EF9A68A76658656F2A362A6B63AAD8B9', 1, '2026-12-17 22:34:21.552953+01', '2026-12-31 22:34:21.552953+01', '::1', '2026-12-17 22:45:02.970212+01', 'C28FDCC4B156AFAFEC245882AA5733297F9A7B574350A326A8DCBAA5EB77FC15', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (7, '57c5a2d3-e778-4dcf-9ad5-df576827e078', 'C28FDCC4B156AFAFEC245882AA5733297F9A7B574350A326A8DCBAA5EB77FC15', 1, '2026-12-17 22:45:03.053521+01', '2026-12-31 22:45:03.053521+01', '::1', '2026-12-17 23:24:15.392151+01', '4C9BFE0D4DDBB61CF878040E496A98064DD5B51E26889D04228D7A556B98E650', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (8, '57c5a2d3-e778-4dcf-9ad5-df576827e078', '4C9BFE0D4DDBB61CF878040E496A98064DD5B51E26889D04228D7A556B98E650', 1, '2026-12-17 23:24:15.569882+01', '2026-12-31 23:24:15.569882+01', '::1', '2026-12-17 23:31:37.783156+01', '85058A4B3A8A9C45FCB0D9F7EC37C7CE19D0FBB3784B22A43BA198A68E509C9C', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (9, '57c5a2d3-e778-4dcf-9ad5-df576827e078', '85058A4B3A8A9C45FCB0D9F7EC37C7CE19D0FBB3784B22A43BA198A68E509C9C', 1, '2026-12-17 23:31:37.805178+01', '2026-12-31 23:31:37.805178+01', '::1', '2026-12-17 23:41:46.430089+01', '41B532B58DDCCAD936793A88043FB35FAF10659FBCE83B6BD6F33FBE7F8F24EF', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (10, '57c5a2d3-e778-4dcf-9ad5-df576827e078', '41B532B58DDCCAD936793A88043FB35FAF10659FBCE83B6BD6F33FBE7F8F24EF', 1, '2026-12-17 23:41:46.649337+01', '2026-12-31 23:41:46.649337+01', '::1', '2026-12-17 23:45:42.698791+01', '33FCBF7799CA864B1E1084572A5FBBDBD9CB08E36E1E88CC174E850684612E1E', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (11, '57c5a2d3-e778-4dcf-9ad5-df576827e078', '33FCBF7799CA864B1E1084572A5FBBDBD9CB08E36E1E88CC174E850684612E1E', 1, '2026-12-17 23:45:42.726705+01', '2026-12-31 23:45:42.726705+01', '::1', '2026-12-18 00:00:13.090329+01', 'D597297D9BF0A640977991BF18D5971785889034C80E3DB2871FAABD155ECA6A', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (12, '57c5a2d3-e778-4dcf-9ad5-df576827e078', 'D597297D9BF0A640977991BF18D5971785889034C80E3DB2871FAABD155ECA6A', 1, '2026-12-18 00:00:13.30492+01', '2027-01-01 00:00:13.30492+01', '::1', '2026-12-18 00:15:37.107369+01', '7B8182726EB9A97EE6203AACDF8B3E707B68A8E81F48C4587F0CC99786F8AC0E', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (13, '57c5a2d3-e778-4dcf-9ad5-df576827e078', '7B8182726EB9A97EE6203AACDF8B3E707B68A8E81F48C4587F0CC99786F8AC0E', 1, '2026-12-18 00:15:37.187325+01', '2027-01-01 00:15:37.187325+01', '::1', '2026-12-18 00:22:02.875461+01', '3328B13B7EDCE02F700E6630073399ADF0861D6C7E6B0707A2957FA09C383BF3', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (14, '57c5a2d3-e778-4dcf-9ad5-df576827e078', '3328B13B7EDCE02F700E6630073399ADF0861D6C7E6B0707A2957FA09C383BF3', 1, '2026-12-18 00:22:03.045668+01', '2027-01-01 00:22:03.045668+01', '::1', '2026-12-18 00:24:05.33081+01', '4531873220584B5B31176212333CC965A37BA4ECBB1C1E0A9ECC7EE94A820A70', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (15, '57c5a2d3-e778-4dcf-9ad5-df576827e078', '4531873220584B5B31176212333CC965A37BA4ECBB1C1E0A9ECC7EE94A820A70', 1, '2026-12-18 00:24:05.335587+01', '2027-01-01 00:24:05.335587+01', '::1', '2026-12-18 00:40:39.794916+01', '98B898B9E0ACBF7692918125B3CFB4367B1EE78420E9A363DCE555E3E737C3A3', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (16, '57c5a2d3-e778-4dcf-9ad5-df576827e078', '98B898B9E0ACBF7692918125B3CFB4367B1EE78420E9A363DCE555E3E737C3A3', 1, '2026-12-18 00:40:39.801319+01', '2027-01-01 00:40:39.801319+01', '::1', '2026-12-18 00:56:33.754436+01', 'E35D9E838DF60F55FD7B0672BFFC4AEA83F9AF0D58EB16F3632E137FEDDD7321', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (17, '57c5a2d3-e778-4dcf-9ad5-df576827e078', 'E35D9E838DF60F55FD7B0672BFFC4AEA83F9AF0D58EB16F3632E137FEDDD7321', 1, '2026-12-18 00:56:33.763992+01', '2027-01-01 00:56:33.763992+01', '::1', '2026-12-18 01:12:16.069926+01', '219FAC9A842F2EAD240C4BCCB3EA38B68DE44E0A3D52885E02EE31048B60A370', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (18, '57c5a2d3-e778-4dcf-9ad5-df576827e078', '219FAC9A842F2EAD240C4BCCB3EA38B68DE44E0A3D52885E02EE31048B60A370', 1, '2026-12-18 01:12:16.210222+01', '2027-01-01 01:12:16.210222+01', '::1', '2026-12-18 01:12:50.407249+01', NULL, 'logout');
INSERT INTO public."RefreshTokens" VALUES (19, '57c5a2d3-e778-4dcf-9ad5-df576827e078', 'C592B503B6AC2C9D1D9525F6A20AF66F5166D4F249110F6B8BF2FDBB40071A5E', 1, '2026-12-18 01:12:58.854779+01', '2027-01-01 01:12:58.854779+01', '::1', '2026-12-18 01:13:17.358985+01', '652C829513687D93219F81D89AC1B62CA76F689D6619CFE5D5FC991C0948E77F', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (20, '57c5a2d3-e778-4dcf-9ad5-df576827e078', '652C829513687D93219F81D89AC1B62CA76F689D6619CFE5D5FC991C0948E77F', 1, '2026-12-18 01:13:17.361491+01', '2027-01-01 01:13:17.361491+01', '::1', '2026-12-18 01:15:19.796567+01', '830F454341D8556FE924A1F3603177758412FF96B36E088AEB8023BA9D7730BF', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (21, '57c5a2d3-e778-4dcf-9ad5-df576827e078', '830F454341D8556FE924A1F3603177758412FF96B36E088AEB8023BA9D7730BF', 1, '2026-12-18 01:15:19.799962+01', '2027-01-01 01:15:19.799962+01', '::1', '2026-12-18 01:20:08.661146+01', '0C99F6EE7C6921982C35B6A0E6DB67FA2E3CC0A1B8949D7ED761E49212E81E0A', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (22, '57c5a2d3-e778-4dcf-9ad5-df576827e078', '0C99F6EE7C6921982C35B6A0E6DB67FA2E3CC0A1B8949D7ED761E49212E81E0A', 1, '2026-12-18 01:20:08.6634+01', '2027-01-01 01:20:08.6634+01', '::1', '2026-12-18 01:23:40.622127+01', 'E719C2EBED048449AA2F6D6097044BC19F82C70C1F4D1F3CF4DE5A904F1F01F6', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (23, '57c5a2d3-e778-4dcf-9ad5-df576827e078', 'E719C2EBED048449AA2F6D6097044BC19F82C70C1F4D1F3CF4DE5A904F1F01F6', 1, '2026-12-18 01:23:40.628312+01', '2027-01-01 01:23:40.628312+01', '::1', '2026-12-18 01:31:51.859956+01', NULL, 'logout');
INSERT INTO public."RefreshTokens" VALUES (24, '57c5a2d3-e778-4dcf-9ad5-df576827e078', '93EF0AC137E46140FEE0DD32BF260A4545C03D24BDAF51A242B1C1ACB2CE746A', 1, '2026-12-18 01:32:27.872568+01', '2027-01-01 01:32:27.872568+01', '::1', NULL, NULL, NULL);
INSERT INTO public."RefreshTokens" VALUES (25, '57c5a2d3-e778-4dcf-9ad5-df576827e078', 'F88538BA02E965890B0B65EAF441E5875EEC45CD6746E33B7A54BB3976F1E839', 1, '2026-12-18 02:46:19.716472+01', '2027-01-01 02:46:19.716472+01', '::1', '2026-12-18 02:46:29.706679+01', NULL, 'logout');
INSERT INTO public."RefreshTokens" VALUES (27, '835741e1-be38-433a-970f-282be0e9ad7a', '4D81F443C269DCE036EAC1FD2E9EC9CBA51E923398C6651072691715925B5466', 1, '2026-12-18 18:24:03.920284+01', '2027-01-01 18:24:03.920284+01', '::1', '2026-12-18 18:42:14.074375+01', NULL, 'logout');
INSERT INTO public."RefreshTokens" VALUES (26, '57c5a2d3-e778-4dcf-9ad5-df576827e078', '818F2A30C6CF9F0A5A0AD2F4BCEF0E939898F9EC914CA053C212D968A773892C', 1, '2026-12-18 18:12:56.696933+01', '2027-01-01 18:12:56.696933+01', '::1', '2026-12-18 19:04:55.148907+01', 'CC772D98695CC34D8463715BEB21F5421D23A9D00F7C04C8AEDC3F9159386FFF', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (28, '835741e1-be38-433a-970f-282be0e9ad7a', '1A040E93DE52256A4F178DAB011CF7E917366D5218784AD1CA43202D6DC361FF', 1, '2026-12-18 19:02:00.165101+01', '2027-01-01 19:02:00.165101+01', '::1', '2026-12-18 19:25:59.166131+01', '5CA86B022CB6272544BB9903DDDDEDE29CF6439AFB0C0298EECAF39AA39122D3', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (30, '835741e1-be38-433a-970f-282be0e9ad7a', '5CA86B022CB6272544BB9903DDDDEDE29CF6439AFB0C0298EECAF39AA39122D3', 1, '2026-12-18 19:25:59.172035+01', '2027-01-01 19:25:59.172035+01', '::1', '2026-12-18 19:26:02.142603+01', '84C22FF101BA697DE4DEB72A3FB8C10EFC4FB667EC1A450E1CF1F2C0F8A6F780', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (31, '835741e1-be38-433a-970f-282be0e9ad7a', '84C22FF101BA697DE4DEB72A3FB8C10EFC4FB667EC1A450E1CF1F2C0F8A6F780', 1, '2026-12-18 19:26:02.144569+01', '2027-01-01 19:26:02.144569+01', '::1', '2026-12-18 19:27:28.713778+01', '1931390B1D89F1BDDA95E202598E91D37AE7DA178D5450C0A451B35644406AB5', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (32, '835741e1-be38-433a-970f-282be0e9ad7a', '1931390B1D89F1BDDA95E202598E91D37AE7DA178D5450C0A451B35644406AB5', 1, '2026-12-18 19:27:28.715683+01', '2027-01-01 19:27:28.715683+01', '::1', '2026-12-18 19:44:31.861245+01', '86DD97FE54752816825C48D96123B7E8F17451EB88CCE959D4587988AD5E2EC8', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (29, '57c5a2d3-e778-4dcf-9ad5-df576827e078', 'CC772D98695CC34D8463715BEB21F5421D23A9D00F7C04C8AEDC3F9159386FFF', 1, '2026-12-18 19:04:55.17972+01', '2027-01-01 19:04:55.17972+01', '::1', '2026-12-18 19:44:39.070095+01', '6B84649A44ADEB5CB27B31A1D2B9735CE205D4183C9E79FA5A4C01E94832453C', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (33, '835741e1-be38-433a-970f-282be0e9ad7a', '86DD97FE54752816825C48D96123B7E8F17451EB88CCE959D4587988AD5E2EC8', 1, '2026-12-18 19:44:31.865274+01', '2027-01-01 19:44:31.865274+01', '::1', '2026-12-18 20:08:10.382379+01', 'F40F4F0B0B135EB63FCD84889EE1B23DE60A2213FFF77872CFCD9AB39DB19854', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (34, '57c5a2d3-e778-4dcf-9ad5-df576827e078', '6B84649A44ADEB5CB27B31A1D2B9735CE205D4183C9E79FA5A4C01E94832453C', 1, '2026-12-18 19:44:39.073203+01', '2027-01-01 19:44:39.073203+01', '::1', '2026-12-18 20:08:13.145163+01', 'D6F87B89BF39FDF748A4E7150561C6CCBE8056AFD1C894B09CAFF4086B115003', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (36, '57c5a2d3-e778-4dcf-9ad5-df576827e078', 'D6F87B89BF39FDF748A4E7150561C6CCBE8056AFD1C894B09CAFF4086B115003', 1, '2026-12-18 20:08:13.148743+01', '2027-01-01 20:08:13.148743+01', '::1', '2026-12-18 20:10:28.732925+01', 'A743654B67F463E1C7E7B52BCB68A95ED70F27690C1A5D2C5FD21324D6ABA9A4', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (37, '57c5a2d3-e778-4dcf-9ad5-df576827e078', 'A743654B67F463E1C7E7B52BCB68A95ED70F27690C1A5D2C5FD21324D6ABA9A4', 1, '2026-12-18 20:10:28.735253+01', '2027-01-01 20:10:28.735253+01', '::1', '2026-12-18 20:10:30.011447+01', '65807644DD8D83555264BBE7624FBEC4B514EB0FE9CE35E43E2BA64641E681A1', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (38, '57c5a2d3-e778-4dcf-9ad5-df576827e078', '65807644DD8D83555264BBE7624FBEC4B514EB0FE9CE35E43E2BA64641E681A1', 1, '2026-12-18 20:10:30.017357+01', '2027-01-01 20:10:30.017357+01', '::1', NULL, NULL, NULL);
INSERT INTO public."RefreshTokens" VALUES (35, '835741e1-be38-433a-970f-282be0e9ad7a', 'F40F4F0B0B135EB63FCD84889EE1B23DE60A2213FFF77872CFCD9AB39DB19854', 1, '2026-12-18 20:08:10.392454+01', '2027-01-01 20:08:10.392454+01', '::1', '2026-12-18 20:23:48.488543+01', '6E0E0D8E503A54E0C80D2D2F06235E824FB74A11759F81CDDB7AA807C915C6BE', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (40, '835741e1-be38-433a-970f-282be0e9ad7a', '6E0E0D8E503A54E0C80D2D2F06235E824FB74A11759F81CDDB7AA807C915C6BE', 1, '2026-12-18 20:23:48.52439+01', '2027-01-01 20:23:48.52439+01', '::1', '2026-12-18 20:39:05.42207+01', '747FA9DE22C97DBD654BFE4FCC56A18097B4ADB249956184AC70249999F0E565', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (39, '57c5a2d3-e778-4dcf-9ad5-df576827e078', '0B3301275FE4CE6A6A4D8C54713BC53FF48F62B48B13414C51122D25F660818A', 1, '2026-12-18 20:16:20.72842+01', '2027-01-01 20:16:20.72842+01', '::1', '2026-12-18 20:41:10.088072+01', '35AD30755B2324B64781B5B9108CCD846579259F5D369CEEB9B387D9373E2F76', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (42, '57c5a2d3-e778-4dcf-9ad5-df576827e078', '35AD30755B2324B64781B5B9108CCD846579259F5D369CEEB9B387D9373E2F76', 1, '2026-12-18 20:41:10.089954+01', '2027-01-01 20:41:10.089954+01', '::1', '2026-12-18 20:57:09.134664+01', '2EAC225B716548BF06A4099A34A2B95CCF665F7323F7B155244CE6BAF32CC26D', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (43, '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2EAC225B716548BF06A4099A34A2B95CCF665F7323F7B155244CE6BAF32CC26D', 1, '2026-12-18 20:57:09.140997+01', '2027-01-01 20:57:09.140997+01', '::1', '2026-12-18 21:13:01.1951+01', '3B1F782A2CA58E9936595A308BEDB529BB8929AE0B0B0EB2F8DEDCD324F050A8', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (41, '835741e1-be38-433a-970f-282be0e9ad7a', '747FA9DE22C97DBD654BFE4FCC56A18097B4ADB249956184AC70249999F0E565', 1, '2026-12-18 20:39:05.439547+01', '2027-01-01 20:39:05.439547+01', '::1', '2026-12-18 21:17:41.46492+01', '8A411436BAEFCEC258E197F1B195BFBEA4FFA864FB9F51E40F3DE0EF5E9577E5', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (45, '835741e1-be38-433a-970f-282be0e9ad7a', '8A411436BAEFCEC258E197F1B195BFBEA4FFA864FB9F51E40F3DE0EF5E9577E5', 1, '2026-12-18 21:17:41.467273+01', '2027-01-01 21:17:41.467273+01', '::1', '2026-12-18 21:17:48.707843+01', 'D292B3BE5D60815C494935F56836B7336E92D6AB8C7CE3CE5AF838148974D80F', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (46, '835741e1-be38-433a-970f-282be0e9ad7a', 'D292B3BE5D60815C494935F56836B7336E92D6AB8C7CE3CE5AF838148974D80F', 1, '2026-12-18 21:17:48.709504+01', '2027-01-01 21:17:48.709504+01', '::1', '2026-12-18 21:18:04.753187+01', '4FEBB7884421B0EDCBEAE6C305375B4D12B5C7A402C627ADDA9998AEB1AC7FAD', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (44, '57c5a2d3-e778-4dcf-9ad5-df576827e078', '3B1F782A2CA58E9936595A308BEDB529BB8929AE0B0B0EB2F8DEDCD324F050A8', 1, '2026-12-18 21:13:01.218353+01', '2027-01-01 21:13:01.218353+01', '::1', '2026-12-18 21:25:31.559984+01', '4F09F3150C3F662A724339F0586CB458721A94CA6176B17D953BF627F445C64B', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (47, '835741e1-be38-433a-970f-282be0e9ad7a', '4FEBB7884421B0EDCBEAE6C305375B4D12B5C7A402C627ADDA9998AEB1AC7FAD', 1, '2026-12-18 21:18:04.754388+01', '2027-01-01 21:18:04.754388+01', '::1', '2026-12-18 21:25:31.871007+01', '2824AA1CC11AFF1510895FA4C7413EE341B9FA56BFE5E669BA69B8594D4B25E2', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (48, '57c5a2d3-e778-4dcf-9ad5-df576827e078', '4F09F3150C3F662A724339F0586CB458721A94CA6176B17D953BF627F445C64B', 1, '2026-12-18 21:25:31.838066+01', '2027-01-01 21:25:31.838066+01', '::1', NULL, NULL, NULL);
INSERT INTO public."RefreshTokens" VALUES (49, '835741e1-be38-433a-970f-282be0e9ad7a', '2824AA1CC11AFF1510895FA4C7413EE341B9FA56BFE5E669BA69B8594D4B25E2', 1, '2026-12-18 21:25:31.877331+01', '2027-01-01 21:25:31.877331+01', '::1', '2026-12-18 21:52:15.712553+01', '59C6E1CED9465F34E4875EA6B0F201C6F167E1661DEC449C31B2BFA538AF7DF8', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (51, '835741e1-be38-433a-970f-282be0e9ad7a', '59C6E1CED9465F34E4875EA6B0F201C6F167E1661DEC449C31B2BFA538AF7DF8', 1, '2026-12-18 21:52:15.744858+01', '2027-01-01 21:52:15.744858+01', '::1', '2026-12-18 21:57:05.773894+01', 'B53782517EEA2AFCF4F53E98AE9E02FEAECF951056600C4AD8F12691FB55BAB6', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (50, '57c5a2d3-e778-4dcf-9ad5-df576827e078', '567395F62C7466F873928D175B25F1A9137F8AA7359B9E61D25552493E090EFE', 1, '2026-12-18 21:52:11.658645+01', '2027-01-01 21:52:11.658645+01', '::1', '2026-12-18 21:57:06.515517+01', '1D79B6FAD79B9828A69A8D42C846B780B466CE63DA16C906E663AA6C8AA8AD3F', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (52, '835741e1-be38-433a-970f-282be0e9ad7a', 'B53782517EEA2AFCF4F53E98AE9E02FEAECF951056600C4AD8F12691FB55BAB6', 1, '2026-12-18 21:57:05.779336+01', '2027-01-01 21:57:05.779336+01', '::1', '2026-12-18 22:00:56.803495+01', '4F6366156DC4EC9ADF61A418073AAEE8AC0B49AD99B84842356834ED28573C54', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (54, '835741e1-be38-433a-970f-282be0e9ad7a', '4F6366156DC4EC9ADF61A418073AAEE8AC0B49AD99B84842356834ED28573C54', 1, '2026-12-18 22:00:56.81033+01', '2027-01-01 22:00:56.81033+01', '::1', '2026-12-18 22:01:26.418913+01', '6E2BA6F0AED58542CC9997BE459D95CBF7410A37BEE38734E4EF30D8C760A533', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (55, '835741e1-be38-433a-970f-282be0e9ad7a', '6E2BA6F0AED58542CC9997BE459D95CBF7410A37BEE38734E4EF30D8C760A533', 1, '2026-12-18 22:01:26.422303+01', '2027-01-01 22:01:26.422303+01', '::1', '2026-12-18 22:07:35.272899+01', '4B0B868B95099A604DF9F5C8EC4F664BC94D498631E9D19F1AD34781DBC723F0', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (53, '57c5a2d3-e778-4dcf-9ad5-df576827e078', '1D79B6FAD79B9828A69A8D42C846B780B466CE63DA16C906E663AA6C8AA8AD3F', 1, '2026-12-18 21:57:06.51968+01', '2027-01-01 21:57:06.51968+01', '::1', '2026-12-18 22:09:57.326931+01', '440971C3CC3C887D3E77B113A353F7AAEBC30232C292B976B90E957876B47FB2', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (57, '57c5a2d3-e778-4dcf-9ad5-df576827e078', '440971C3CC3C887D3E77B113A353F7AAEBC30232C292B976B90E957876B47FB2', 1, '2026-12-18 22:09:57.329618+01', '2027-01-01 22:09:57.329618+01', '::1', '2026-12-18 22:12:57.873523+01', '63E10F1354DB20677C22E693AB5614F1E8F564CACAB5B462182DDD9DB36C8065', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (56, '835741e1-be38-433a-970f-282be0e9ad7a', '4B0B868B95099A604DF9F5C8EC4F664BC94D498631E9D19F1AD34781DBC723F0', 1, '2026-12-18 22:07:35.287497+01', '2027-01-01 22:07:35.287497+01', '::1', '2026-12-18 22:12:58.109118+01', '7FAA4CB3CF8DE811F993B6A2FED04344B70D88A7C704F25E578BC51D11634008', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (59, '835741e1-be38-433a-970f-282be0e9ad7a', '7FAA4CB3CF8DE811F993B6A2FED04344B70D88A7C704F25E578BC51D11634008', 1, '2026-12-18 22:12:58.11193+01', '2027-01-01 22:12:58.11193+01', '::1', '2026-12-18 22:13:23.542981+01', '90AE6E3942390A0F49176B17A9490855D65A47ADB4EC1E3CE4114A51985B32B5', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (60, '835741e1-be38-433a-970f-282be0e9ad7a', '90AE6E3942390A0F49176B17A9490855D65A47ADB4EC1E3CE4114A51985B32B5', 1, '2026-12-18 22:13:23.549857+01', '2027-01-01 22:13:23.549857+01', '::1', '2026-12-18 22:16:03.103755+01', 'CC99B7C66304AD74399CB51B16772D921418BEED002B8DEB39234B9C6FE46C0A', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (58, '57c5a2d3-e778-4dcf-9ad5-df576827e078', '63E10F1354DB20677C22E693AB5614F1E8F564CACAB5B462182DDD9DB36C8065', 1, '2026-12-18 22:12:57.87659+01', '2027-01-01 22:12:57.87659+01', '::1', '2026-12-18 22:16:03.680327+01', '9C2CC7D0C4D1B00D9AC15D37CA7BD2808565044C0FE6524B412E8B50ED927FBD', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (61, '835741e1-be38-433a-970f-282be0e9ad7a', 'CC99B7C66304AD74399CB51B16772D921418BEED002B8DEB39234B9C6FE46C0A', 1, '2026-12-18 22:16:03.107686+01', '2027-01-01 22:16:03.107686+01', '::1', '2026-12-18 22:21:51.078675+01', '988649BAC598A49235BE345D6A3D2B1CFB23FD53AEF6152768236586D9FB5CD9', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (62, '57c5a2d3-e778-4dcf-9ad5-df576827e078', '9C2CC7D0C4D1B00D9AC15D37CA7BD2808565044C0FE6524B412E8B50ED927FBD', 1, '2026-12-18 22:16:03.682459+01', '2027-01-01 22:16:03.682459+01', '::1', '2026-12-18 22:27:34.157073+01', '2DCE11E5304D00EC663C43E3D72A0AC9909D31B2C13FAAE3989E436071EE8982', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (64, '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2DCE11E5304D00EC663C43E3D72A0AC9909D31B2C13FAAE3989E436071EE8982', 1, '2026-12-18 22:27:34.161432+01', '2027-01-01 22:27:34.161432+01', '::1', NULL, NULL, NULL);
INSERT INTO public."RefreshTokens" VALUES (63, '835741e1-be38-433a-970f-282be0e9ad7a', '988649BAC598A49235BE345D6A3D2B1CFB23FD53AEF6152768236586D9FB5CD9', 1, '2026-12-18 22:21:51.090305+01', '2027-01-01 22:21:51.090305+01', '::1', '2026-12-18 22:27:34.335747+01', '5202BB22C3E6BA56FA86519F77345D63DA36F88317AB57C1F4E953C9E0D4D1FC', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (65, '835741e1-be38-433a-970f-282be0e9ad7a', '5202BB22C3E6BA56FA86519F77345D63DA36F88317AB57C1F4E953C9E0D4D1FC', 1, '2026-12-18 22:27:34.339329+01', '2027-01-01 22:27:34.339329+01', '::1', '2026-12-18 22:35:56.558703+01', 'C9E19977AE2683097CB4D7DACD25730A26650756DA3E1B0F40A952F30E10C837', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (66, '835741e1-be38-433a-970f-282be0e9ad7a', 'C9E19977AE2683097CB4D7DACD25730A26650756DA3E1B0F40A952F30E10C837', 1, '2026-12-18 22:35:56.561077+01', '2027-01-01 22:35:56.561077+01', '::1', '2026-12-18 22:47:29.500385+01', '52F58D931386B9FC71032F333459047428865A0DE45D8108CF974CDB1B2B865B', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (67, '835741e1-be38-433a-970f-282be0e9ad7a', '52F58D931386B9FC71032F333459047428865A0DE45D8108CF974CDB1B2B865B', 1, '2026-12-18 22:47:29.506857+01', '2027-01-01 22:47:29.506857+01', '::1', '2026-12-18 22:58:52.527838+01', 'CFC9B929B51B5F232EE9D2BD620D0494A4710901CF3F471F1C875201C1596BB2', 'rotated');
INSERT INTO public."RefreshTokens" VALUES (68, '835741e1-be38-433a-970f-282be0e9ad7a', 'CFC9B929B51B5F232EE9D2BD620D0494A4710901CF3F471F1C875201C1596BB2', 1, '2026-12-18 22:58:52.537041+01', '2027-01-01 22:58:52.537041+01', '::1', NULL, NULL, NULL);


--
-- Data for Name: StockMovements; Type: TABLE DATA; Schema: public; Owner: postgres
--

INSERT INTO public."StockMovements" VALUES (1, 1, NULL, NULL, 'In', 12, 12, 'Stock initial', NULL, '2026-12-17 22:48:35.233217+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-17 22:48:35.233217+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."StockMovements" VALUES (2, 9, NULL, NULL, 'In', 8, 8, 'Stock initial', NULL, '2026-12-18 00:05:24.503856+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:05:24.503856+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."StockMovements" VALUES (3, 9, 1, 'M / bleu', 'Adjustment', 8, 8, 'Stock du produit attribué à sa première variante', NULL, '2026-12-18 00:22:31.345638+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:22:31.345638+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."StockMovements" VALUES (4, 9, 2, 'noir', 'In', 5, 5, 'Stock initial', NULL, '2026-12-18 00:23:15.408068+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:23:15.408068+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."StockMovements" VALUES (5, 11, NULL, NULL, 'In', 44, 44, 'Stock initial', NULL, '2026-12-18 00:33:08.172832+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:33:08.172832+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."StockMovements" VALUES (6, 12, NULL, NULL, 'In', 7, 7, 'Stock initial', NULL, '2026-12-18 00:34:30.953116+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:34:30.953116+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."StockMovements" VALUES (7, 13, NULL, NULL, 'In', 5, 5, 'Stock initial', NULL, '2026-12-18 00:36:42.157552+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:36:42.157552+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."StockMovements" VALUES (8, 13, 3, 'M / beige', 'Adjustment', 5, 5, 'Stock du produit attribué à sa première variante', NULL, '2026-12-18 00:38:24.607346+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:38:24.607346+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."StockMovements" VALUES (9, 14, NULL, NULL, 'In', 78, 78, 'Stock initial', NULL, '2026-12-18 00:40:39.910388+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:40:39.910388+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."StockMovements" VALUES (10, 15, NULL, NULL, 'In', 7, 7, 'Stock initial', NULL, '2026-12-18 00:43:03.778534+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:43:03.778534+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."StockMovements" VALUES (11, 15, 4, 'M / gold, white dial, black leather', 'Adjustment', 7, 7, 'Stock du produit attribué à sa première variante', NULL, '2026-12-18 00:43:48.034396+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:43:48.034396+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."StockMovements" VALUES (12, 15, 5, 'L / gold, cream dial, brown leather', 'In', 7, 7, 'Stock initial', NULL, '2026-12-18 00:44:23.741809+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:44:23.741809+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."StockMovements" VALUES (13, 16, NULL, NULL, 'In', 8, 8, 'Stock initial', NULL, '2026-12-18 00:46:28.95219+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:46:28.95219+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."StockMovements" VALUES (14, 16, 6, 'burgandy', 'Adjustment', 8, 8, 'Stock du produit attribué à sa première variante', NULL, '2026-12-18 00:47:37.401707+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:47:37.401707+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."StockMovements" VALUES (15, 16, 7, 'hampagne dial, brown leather', 'In', 7, 7, 'Stock initial', NULL, '2026-12-18 00:48:11.107196+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:48:11.107196+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."StockMovements" VALUES (16, 17, 9, 'rose gold', 'In', 7, 7, 'Stock initial', NULL, '2026-12-18 00:54:44.508296+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:54:44.508296+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."StockMovements" VALUES (17, 16, 10, 'golden steel', 'In', 3, 3, 'Stock initial', NULL, '2026-12-18 00:56:33.84749+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:56:33.84749+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."StockMovements" VALUES (18, 18, NULL, NULL, 'In', 15, 15, 'Stock initial', NULL, '2026-12-18 00:59:51.686346+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 00:59:51.686346+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."StockMovements" VALUES (19, 18, 11, 'brown leather strap', 'Adjustment', 15, 15, 'Stock du produit attribué à sa première variante', NULL, '2026-12-18 01:00:08.240826+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 01:00:08.240826+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."StockMovements" VALUES (20, 18, 12, 'brown steel watch', 'In', 4, 4, 'Stock initial', NULL, '2026-12-18 01:01:11.101889+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 01:01:11.101889+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."StockMovements" VALUES (21, 18, 13, 'beige leather strap', 'In', 3, 3, 'Stock initial', NULL, '2026-12-18 01:01:32.458194+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 01:01:32.458194+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."StockMovements" VALUES (22, 19, NULL, NULL, 'In', 4, 4, 'Stock initial', NULL, '2026-12-18 01:02:50.199385+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 01:02:50.199385+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."StockMovements" VALUES (23, 18, 13, 'beige leather strap', 'In', 15, 18, NULL, NULL, '2026-12-18 01:15:13.006071+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 01:15:13.006071+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."StockMovements" VALUES (24, 16, 10, 'golden steel', 'In', 15, 18, 'no idea yet', NULL, '2026-12-18 01:16:03.67255+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 01:16:03.67255+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."StockMovements" VALUES (25, 3, NULL, NULL, 'Adjustment', 10, 30, 'Correction de saisie', NULL, '2026-12-18 01:18:51.469526+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 01:18:51.469526+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."StockMovements" VALUES (26, 20, NULL, NULL, 'In', 7, 7, 'Stock initial', NULL, '2026-12-18 20:56:39.116446+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 20:56:39.116446+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."StockMovements" VALUES (27, 21, NULL, NULL, 'In', 8, 8, 'Stock initial', NULL, '2026-12-18 20:59:15.29082+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 20:59:15.29082+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."StockMovements" VALUES (28, 21, 14, 'blanc', 'Adjustment', 8, 8, 'Stock du produit attribué à sa première variante', NULL, '2026-12-18 21:00:06.238702+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 21:00:06.238702+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."StockMovements" VALUES (29, 22, NULL, NULL, 'In', 7, 7, 'Stock initial', NULL, '2026-12-18 21:01:23.575007+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 21:01:23.575007+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."StockMovements" VALUES (30, 23, NULL, NULL, 'In', 4, 4, 'Stock initial', NULL, '2026-12-18 21:02:59.613605+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 21:02:59.613605+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."StockMovements" VALUES (31, 7, 15, 'black', 'Adjustment', 25, 25, 'Stock du produit attribué à sa première variante', NULL, '2026-12-18 21:09:22.860414+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 21:09:22.860414+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);
INSERT INTO public."StockMovements" VALUES (32, 7, 17, 'maron', 'In', 14, 14, 'Stock initial', NULL, '2026-12-18 21:09:55.94772+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', '2026-12-18 21:09:55.94772+01', '57c5a2d3-e778-4dcf-9ad5-df576827e078', 1);


--
-- Data for Name: StoreMembers; Type: TABLE DATA; Schema: public; Owner: postgres
--

INSERT INTO public."StoreMembers" VALUES (1, '57c5a2d3-e778-4dcf-9ad5-df576827e078', 'Owner', 'Active', NULL, '2026-12-17 19:00:50.769695+01', '2026-12-17 19:00:51.121066+01', NULL, '2026-12-17 19:00:51.121066+01', NULL, 1);


--
-- Data for Name: Subscriptions; Type: TABLE DATA; Schema: public; Owner: postgres
--

INSERT INTO public."Subscriptions" VALUES (1, NULL, NULL, 'Trial', '2026-12-31 19:00:50.769695+01', NULL, NULL, NULL, NULL, NULL, NULL, '2026-12-17 19:00:51.121079+01', NULL, '2026-12-17 19:00:51.121079+01', NULL, 1);


--
-- Data for Name: __EFMigrationsHistory; Type: TABLE DATA; Schema: public; Owner: postgres
--

INSERT INTO public."__EFMigrationsHistory" VALUES ('20261217025524_InitialCreate', '10.0.16');
INSERT INTO public."__EFMigrationsHistory" VALUES ('20261217151631_AddPendingRegistrations', '10.0.16');
INSERT INTO public."__EFMigrationsHistory" VALUES ('20261217160629_AddPasswordResetCodes', '10.0.16');
INSERT INTO public."__EFMigrationsHistory" VALUES ('20261217185934_AddCatalogue', '10.0.16');
INSERT INTO public."__EFMigrationsHistory" VALUES ('20261218013940_AddCustomerRegistrations', '10.0.16');
INSERT INTO public."__EFMigrationsHistory" VALUES ('20261218021611_AddCartAndDeliveryMethods', '10.0.16');
INSERT INTO public."__EFMigrationsHistory" VALUES ('20261218023528_AddOrders', '10.0.16');
INSERT INTO public."__EFMigrationsHistory" VALUES ('20261218191528_AddDeliveryMethodDetails', '10.0.16');


--
-- Name: AspNetRoleClaims_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: postgres
--

SELECT pg_catalog.setval('public."AspNetRoleClaims_Id_seq"', 1, false);


--
-- Name: AspNetUserClaims_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: postgres
--

SELECT pg_catalog.setval('public."AspNetUserClaims_Id_seq"', 1, false);


--
-- Name: AuditLogs_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: postgres
--

SELECT pg_catalog.setval('public."AuditLogs_Id_seq"', 23, true);


--
-- Name: CartItems_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: postgres
--

SELECT pg_catalog.setval('public."CartItems_Id_seq"', 6, true);


--
-- Name: Carts_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: postgres
--

SELECT pg_catalog.setval('public."Carts_Id_seq"', 1, true);


--
-- Name: Categories_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: postgres
--

SELECT pg_catalog.setval('public."Categories_Id_seq"', 26, true);


--
-- Name: CustomerAddresses_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: postgres
--

SELECT pg_catalog.setval('public."CustomerAddresses_Id_seq"', 1, true);


--
-- Name: CustomerRegistrations_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: postgres
--

SELECT pg_catalog.setval('public."CustomerRegistrations_Id_seq"', 1, true);


--
-- Name: Customers_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: postgres
--

SELECT pg_catalog.setval('public."Customers_Id_seq"', 1, true);


--
-- Name: DeliveryMethods_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: postgres
--

SELECT pg_catalog.setval('public."DeliveryMethods_Id_seq"', 3, true);


--
-- Name: OrderItems_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: postgres
--

SELECT pg_catalog.setval('public."OrderItems_Id_seq"', 5, true);


--
-- Name: OrderStatusHistory_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: postgres
--

SELECT pg_catalog.setval('public."OrderStatusHistory_Id_seq"', 2, true);


--
-- Name: Orders_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: postgres
--

SELECT pg_catalog.setval('public."Orders_Id_seq"', 2, true);


--
-- Name: PasswordResetCodes_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: postgres
--

SELECT pg_catalog.setval('public."PasswordResetCodes_Id_seq"', 1, false);


--
-- Name: Payments_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: postgres
--

SELECT pg_catalog.setval('public."Payments_Id_seq"', 2, true);


--
-- Name: PendingRegistrations_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: postgres
--

SELECT pg_catalog.setval('public."PendingRegistrations_Id_seq"', 1, true);


--
-- Name: Plans_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: postgres
--

SELECT pg_catalog.setval('public."Plans_Id_seq"', 3, true);


--
-- Name: ProductImages_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: postgres
--

SELECT pg_catalog.setval('public."ProductImages_Id_seq"', 35, true);


--
-- Name: ProductVariants_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: postgres
--

SELECT pg_catalog.setval('public."ProductVariants_Id_seq"', 17, true);


--
-- Name: Products_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: postgres
--

SELECT pg_catalog.setval('public."Products_Id_seq"', 23, true);


--
-- Name: RefreshTokens_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: postgres
--

SELECT pg_catalog.setval('public."RefreshTokens_Id_seq"', 68, true);


--
-- Name: StockMovements_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: postgres
--

SELECT pg_catalog.setval('public."StockMovements_Id_seq"', 32, true);


--
-- Name: StoreMembers_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: postgres
--

SELECT pg_catalog.setval('public."StoreMembers_Id_seq"', 1, true);


--
-- Name: Stores_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: postgres
--

SELECT pg_catalog.setval('public."Stores_Id_seq"', 1, true);


--
-- Name: Subscriptions_Id_seq; Type: SEQUENCE SET; Schema: public; Owner: postgres
--

SELECT pg_catalog.setval('public."Subscriptions_Id_seq"', 1, true);


--
-- PostgreSQL database dump complete
--

\unrestrict E8vMXnMmff5AvYtJch839iU7UnQqXUK6G68hWtAhmZCZag58P3phQQMDZzQpWUI

