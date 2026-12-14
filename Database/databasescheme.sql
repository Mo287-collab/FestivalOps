
DROP DATABASE IF EXISTS festival_ops;

CREATE DATABASE festival_ops
    DEFAULT CHARACTER SET utf8mb4
    DEFAULT COLLATE utf8mb4_unicode_ci;

USE festival_ops;

CREATE TABLE person (
    person_id  INT UNSIGNED NOT NULL AUTO_INCREMENT,
    name       VARCHAR(100) NOT NULL,
    telephone  VARCHAR(20)  NOT NULL,   -- text, not a number: keeps +44 and leading zeros
    email      VARCHAR(255) NOT NULL,
    role       ENUM('Performer', 'Crew', 'Vendor') NOT NULL,
    CONSTRAINT pk_person       PRIMARY KEY (person_id),
    CONSTRAINT uq_person_email UNIQUE (email),
    CONSTRAINT chk_person_name CHECK (CHAR_LENGTH(TRIM(name)) > 0)
) ENGINE = InnoDB;

CREATE TABLE performer (
    person_id  INT UNSIGNED  NOT NULL,
    fee        DECIMAL(10, 2) NOT NULL,
    CONSTRAINT pk_performer        PRIMARY KEY (person_id),
    CONSTRAINT fk_performer_person FOREIGN KEY (person_id)
        REFERENCES person (person_id) ON DELETE CASCADE,
    CONSTRAINT chk_performer_fee   CHECK (fee >= 0)
) ENGINE = InnoDB;

CREATE TABLE crew (
    person_id        INT UNSIGNED   NOT NULL,
    hourly_rate      DECIMAL(8, 2)  NOT NULL,
    employment_type  ENUM('FullTime', 'PartTime') NOT NULL,
    weekly_hours     TINYINT UNSIGNED NOT NULL,
    CONSTRAINT pk_crew        PRIMARY KEY (person_id),
    CONSTRAINT fk_crew_person FOREIGN KEY (person_id)
        REFERENCES person (person_id) ON DELETE CASCADE,
    CONSTRAINT chk_crew_rate  CHECK (hourly_rate >= 0),
    -- Cross-field rule: the allowed hours depend on the employment type.
    CONSTRAINT chk_crew_hours CHECK (
        (employment_type = 'FullTime' AND weekly_hours BETWEEN 25 AND 40) OR
        (employment_type = 'PartTime' AND weekly_hours BETWEEN 1 AND 24))
) ENGINE = InnoDB;

CREATE TABLE vendor (
    person_id   INT UNSIGNED NOT NULL,
    stall_name  VARCHAR(100) NOT NULL,   -- the vendor's trading / stall name
    CONSTRAINT pk_vendor        PRIMARY KEY (person_id),
    CONSTRAINT fk_vendor_person FOREIGN KEY (person_id)
        REFERENCES person (person_id) ON DELETE CASCADE,
    CONSTRAINT chk_vendor_stall CHECK (CHAR_LENGTH(TRIM(stall_name)) > 0)
) ENGINE = InnoDB;


CREATE TABLE genre (
    genre_id  INT UNSIGNED NOT NULL AUTO_INCREMENT,
    name      VARCHAR(50)  NOT NULL,
    CONSTRAINT pk_genre      PRIMARY KEY (genre_id),
    CONSTRAINT uq_genre_name UNIQUE (name)
) ENGINE = InnoDB;

CREATE TABLE performer_genre (
    person_id  INT UNSIGNED NOT NULL,
    genre_id   INT UNSIGNED NOT NULL,
    CONSTRAINT pk_performer_genre PRIMARY KEY (person_id, genre_id),
    CONSTRAINT fk_pg_performer    FOREIGN KEY (person_id)
        REFERENCES performer (person_id) ON DELETE CASCADE,
    CONSTRAINT fk_pg_genre        FOREIGN KEY (genre_id)
        REFERENCES genre (genre_id) ON DELETE RESTRICT
) ENGINE = InnoDB;

CREATE TABLE product_category (
    category_id  INT UNSIGNED NOT NULL AUTO_INCREMENT,
    name         VARCHAR(50)  NOT NULL,
    CONSTRAINT pk_product_category      PRIMARY KEY (category_id),
    CONSTRAINT uq_product_category_name UNIQUE (name)
) ENGINE = InnoDB;

CREATE TABLE vendor_category (
    person_id    INT UNSIGNED NOT NULL,
    category_id  INT UNSIGNED NOT NULL,
    CONSTRAINT pk_vendor_category PRIMARY KEY (person_id, category_id),
    CONSTRAINT fk_vc_vendor       FOREIGN KEY (person_id)
        REFERENCES vendor (person_id) ON DELETE CASCADE,
    CONSTRAINT fk_vc_category     FOREIGN KEY (category_id)
        REFERENCES product_category (category_id) ON DELETE RESTRICT
) ENGINE = InnoDB;
