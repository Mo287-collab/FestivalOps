-- =====================================================================
-- sampledata.sql
-- Sample data for the Festival Operations System.
-- Run AFTER databasescheme.sql.
--
-- Meets the brief's minimum:
--   2 performers (2 genres each), 2 crew, 2 vendors (3 categories each).
-- Includes one FullTime and one PartTime crew member so both branches
-- of the weekly-hours rule are demonstrated.
-- All names, phone numbers and emails are fictional.
-- =====================================================================

USE festival_ops;

-- ---------------------------------------------------------------------
-- Lookup data
-- ---------------------------------------------------------------------
INSERT INTO genre (genre_id, name) VALUES
    (1, 'Electronic'),
    (2, 'House'),
    (3, 'Indie Pop'),
    (4, 'Rock'),
    (5, 'Jazz');

INSERT INTO product_category (category_id, name) VALUES
    (1, 'Food'),
    (2, 'Hot Food'),
    (3, 'Vegetarian'),
    (4, 'Merchandise'),
    (5, 'Clothing'),
    (6, 'Accessories'),
    (7, 'Drinks');

-- ---------------------------------------------------------------------
-- People (parent rows first, then their role-specific rows).
-- IDs are explicit so the child inserts below are easy to follow;
-- AUTO_INCREMENT continues from the highest value afterwards.
-- ---------------------------------------------------------------------
INSERT INTO person (person_id, name, telephone, email, role) VALUES
    (1, 'Mia Collins',      '0743549171', 'mia.collins@gmail.com',      'Performer'),
    (2, 'Jonas Reyes',      '07700 900102', 'jonas.reyes@gmail.com',      'Performer'),
    (3, 'Daniel Whitfield', '07700 900103', 'daniel.whitfield@gmail.com', 'Crew'),
    (4, 'Priya Nair',       '07700 900104', 'priya.nair@gmail.com',       'Crew'),
    (5, 'Sofia Marino',     '07700 900105', 'sofia.marino@gmail.com',     'Vendor'),
    (6, 'Kwame Boateng',    '07700 900106', 'kwame.boateng@gmail.com',    'Vendor');

-- Performers: fee per set
INSERT INTO performer (person_id, fee) VALUES
    (1, 4500.00),
    (2, 6200.50);

-- Performer genres (2 each)
INSERT INTO performer_genre (person_id, genre_id) VALUES
    (1, 3), (1, 4),     -- Mia Collins:  Indie Pop, Rock
    (2, 1), (2, 2);     -- Jonas Reyes:  Electronic, House

-- Crew: one FullTime (25-40 h) and one PartTime (1-24 h)
INSERT INTO crew (person_id, hourly_rate, employment_type, weekly_hours) VALUES
    (3, 18.50, 'FullTime', 38),
    (4, 14.00, 'PartTime', 16);

-- Vendors
INSERT INTO vendor (person_id, stall_name) VALUES
    (5, 'Marino''s Wood-Fired Pizza'),
    (6, 'Boateng Streetwear');

-- Vendor product categories (3 each)
INSERT INTO vendor_category (person_id, category_id) VALUES
    (5, 1), (5, 2), (5, 3),     -- Pizza stall:  Food, Hot Food, Vegetarian
    (6, 4), (6, 5), (6, 6);     -- Streetwear:   Merchandise, Clothing, Accessories
