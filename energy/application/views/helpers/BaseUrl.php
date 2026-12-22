<?php

class Zend_View_Helper_BaseUrl extends Zend_View_Helper_Abstract
{
    protected $_baseUrl;

    public function baseUrl()
    {
        if ($this->_baseUrl === null) {
            $this->_baseUrl = Zend_Controller_Front::getInstance()->getBaseUrl();
        }
        return $this->_baseUrl;
    }
}